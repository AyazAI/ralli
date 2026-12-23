using Ralli.Core;
using Ralli.Drawing;
using SkiaSharp;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace Ralli.Views;

/// <summary>Photo in, scraps out: finds each piece of cloth, measures it against a sheet of paper and keeps a sample of it.</summary>
public sealed partial class ScanView : UserControl
{
    private const double NarrowWidth = 820;
    private static AppState State => AppState.Current;

    private SKBitmap? _bitmap;
    private SKImage? _image;
    private double _shrink = 1;
    private List<(FoundPiece Piece, PieceUse Use)> _pieces = [];
    private int _selected = -1;

    /// <summary>Raised with true when scraps were added.</summary>
    public event Action<bool>? Closed;

    public ScanView()
    {
        InitializeComponent();
        PaperBox.ItemsSource = Reference.All.Select(r => r.Name).ToList();
        PaperBox.SelectedIndex = 0;
        Status.Text = "The paper tells the app how big everything is. A bank card works too.";
        SizeChanged += (_, _) => Arrange();
        Photo.SizeChanged += (_, _) => ShowLabels();
    }

    private FoundPiece? Paper => _pieces.Where(p => p.Use == PieceUse.Paper).Select(p => p.Piece).FirstOrDefault();

    private double? CmPerPixel => Paper is { } paper ? Reference.All[Math.Max(0, PaperBox.SelectedIndex)].CmPerPixel(paper) : null;

    private void Arrange()
    {
        var narrow = ActualWidth < NarrowWidth;
        SideColumn.Width = new GridLength(narrow ? 0 : 340);
        Grid.SetColumn(Side, narrow ? 0 : 1);
        Grid.SetRow(Side, narrow ? 1 : 0);
        Grid.SetColumnSpan(Side, narrow ? 2 : 1);
        Grid.SetColumnSpan(Frame, narrow ? 2 : 1);
        var width = Math.Min(ActualWidth, 1320) - 40 - (narrow ? 0 : 364);
        var ratio = _image is null ? 0.7 : (double)_image.Height / _image.Width;
        Frame.Height = Math.Max(200, Math.Min(width * ratio, narrow ? ActualHeight * 0.55 : ActualHeight - 40));
    }

    private async void OnChoose(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.PicturesLibrary, ViewMode = PickerViewMode.Thumbnail };
        foreach (var type in new[] { ".jpg", ".jpeg", ".png", ".webp" })
        {
            picker.FileTypeFilter.Add(type);
        }
        if (App.MainWindow is { } window)
        {
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(window));
        }
        if (await picker.PickSingleFileAsync() is { } file)
        {
            await Read(file);
        }
    }

    private async void OnSample(object sender, RoutedEventArgs e) =>
        await Read(await StorageFile.GetFileFromApplicationUriAsync(new Uri("ms-appx:///Assets/SampleScraps.jpg")));

    private async Task Read(StorageFile file)
    {
        Status.Text = "Looking for scraps…";
        ChooseButton.IsEnabled = SampleButton.IsEnabled = false;
        try
        {
            byte[] bytes;
            using (var stream = await file.OpenStreamForReadAsync())
            using (var memory = new MemoryStream())
            {
                await stream.CopyToAsync(memory);
                bytes = memory.ToArray();
            }
            if (ClothPhoto.Load(bytes) is not { } bitmap)
            {
                Status.Text = "That file could not be opened as a picture. Try a JPEG or PNG photo.";
                return;
            }
            _image?.Dispose();
            _bitmap?.Dispose();
            _bitmap = bitmap;
            _image = SKImage.FromBitmap(bitmap);
            _pieces = [];
            _selected = -1;
            EmptyText.Visibility = Visibility.Collapsed;
            Arrange();
            Show();
            Status.Text = "Looking for scraps…";
            await Task.Delay(60); // Let the photo appear before the search takes the thread.

            (var picture, _shrink) = ClothPhoto.ForSearch(bitmap);
            var found = ScrapFinder.Find(picture);
            var paper = ScrapFinder.GuessPaper(found);
            _pieces = [.. found.Select(p => (p, p == paper ? PieceUse.Paper : PieceUse.Scrap))];
            Show();
        }
        finally
        {
            ChooseButton.IsEnabled = SampleButton.IsEnabled = true;
        }
    }

    private void Show()
    {
        Photo.Show(_image, _shrink, _pieces, _selected);
        ShowLabels();

        var scraps = _pieces.Count(p => p.Use == PieceUse.Scrap);
        var ready = scraps > 0 && Paper is not null;
        PaperBox.Visibility = AddButton.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        ChooseButton.Style = ready ? null : (Style)Application.Current.Resources["AccentButtonStyle"];
        ChooseButton.Content = _image is null ? "Take or choose a photo" : "Choose another photo";
        SampleButton.Visibility = _image is null ? Visibility.Visible : Visibility.Collapsed;
        AddButton.Content = scraps == 1 ? "Add this scrap and plan a quilt" : $"Add {scraps} scraps and plan a quilt";
        Status.Text = _pieces.Count == 0
                ? "No scraps stand out. Use a plain surface in a different colour, and leave a gap between pieces."
            : Paper is null
                ? $"Found {_pieces.Count} {(_pieces.Count == 1 ? "piece" : "pieces")}, but not the paper. Tap the paper or card in the photo to set the scale."
            : $"Found {scraps} {(scraps == 1 ? "scrap" : "scraps")} and the paper. Each outline is the largest clean rectangle you can cut. Tap a piece to change it.";

        PiecePanel.Visibility = _selected >= 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_selected >= 0)
        {
            var (piece, use) = _pieces[_selected];
            PieceTitle.Text = use == PieceUse.Paper ? "The paper" : NameOf(piece) + (SizeOf(piece) is { } size ? $", {State.Size(size.Width, size.Height)}" : "");
            LeaveOutButton.Content = use == PieceUse.LeftOut ? "Use this scrap" : "Leave this out";
            PaperButton.Visibility = use == PieceUse.Paper ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private void ShowLabels()
    {
        Labels.Children.Clear();
        var roomy = ActualWidth >= 700;
        foreach (var (piece, use) in _pieces)
        {
            if (use == PieceUse.LeftOut || SizeOf(piece) is not { } size)
            {
                continue;
            }
            var text = State.Size(size.Width, size.Height);
            var label = new Border
            {
                Background = (Brush)Application.Current.Resources["InkBrush"], CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 3, 7, 3),
                Child = new TextBlock
                {
                    Text = use == PieceUse.Paper ? "Paper" : roomy ? text : text[..text.LastIndexOf(' ')], // No unit on a phone.
                    FontSize = roomy ? 12 : 11,
                    FontFamily = (FontFamily)Application.Current.Resources["StrongFont"],
                    Foreground = use == PieceUse.Paper ? (Brush)Application.Current.Resources["MustardBrush"] : new SolidColorBrush(Microsoft.UI.Colors.White),
                },
            };
            label.Measure(new Windows.Foundation.Size(300, 60));
            var center = Photo.CenterOf(piece);
            Canvas.SetLeft(label, center.X - label.DesiredSize.Width / 2);
            Canvas.SetTop(label, center.Y - label.DesiredSize.Height / 2);
            Labels.Children.Add(label);
        }
    }

    private (double Width, double Height)? SizeOf(FoundPiece piece) =>
        CmPerPixel is { } scale ? (ScrapFinder.UsableCm(piece.Width * scale), ScrapFinder.UsableCm(piece.Height * scale)) : null;

    private static string NameOf(FoundPiece piece)
    {
        string main = Palette.Nearest(piece.Color), accent = Palette.Nearest(piece.Accent);
        return piece.TwoTone && main != accent ? $"{main} and {accent.ToLowerInvariant()}" : main;
    }

    private void OnPhotoTapped(object sender, TappedRoutedEventArgs e)
    {
        _selected = Photo.PieceAt(e.GetPosition(Photo));
        if (_selected >= 0 && Paper is null)
        {
            SetUse(PieceUse.Paper);
            return;
        }
        Show();
    }

    private void OnLeaveOut(object sender, RoutedEventArgs e) =>
        SetUse(_pieces[_selected].Use == PieceUse.LeftOut ? PieceUse.Scrap : PieceUse.LeftOut);

    private void OnPaper(object sender, RoutedEventArgs e) => SetUse(PieceUse.Paper);

    private void SetUse(PieceUse use)
    {
        if (use == PieceUse.Paper)
        {
            _pieces = [.. _pieces.Select(p => p.Use == PieceUse.Paper ? (p.Piece, PieceUse.Scrap) : p)];
        }
        _pieces[_selected] = (_pieces[_selected].Piece, use);
        _selected = -1;
        Show();
    }

    private void OnPaperSize(object sender, SelectionChangedEventArgs e)
    {
        if (_pieces.Count > 0)
        {
            Show();
        }
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        if (_bitmap is not { } bitmap || CmPerPixel is not { } scale)
        {
            return;
        }
        var names = State.Project.Fabrics.Select(f => f.Name).ToHashSet();
        var scraps = new List<Fabric>();
        foreach (var (piece, _) in _pieces.Where(p => p.Use == PieceUse.Scrap))
        {
            var name = NameOf(piece);
            for (var number = 2; !names.Add(name); number++)
            {
                name = $"{NameOf(piece)} {number}";
            }
            var (jpeg, side) = ClothPhoto.Sample(bitmap, piece, _shrink);
            var (width, height) = SizeOf(piece)!.Value;
            scraps.Add(new Fabric(Guid.NewGuid().ToString("N"), name, piece.Color, piece.Accent, Print.Solid, width, height, jpeg, side / _shrink * scale));
        }
        State.AddScraps(scraps);
        Closed?.Invoke(true);
    }

    private void OnBack(object sender, RoutedEventArgs e) => Closed?.Invoke(false);
}
