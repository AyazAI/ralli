using Ralli.Core;
using Ralli.Drawing;

namespace Ralli.Views;

public sealed partial class ScrapsView : UserControl
{
    private static AppState State => AppState.Current;
    private string _shown = "";

    public event Action? QuiltRequested;

    public ScrapsView()
    {
        InitializeComponent();
        Scan.Closed += added =>
        {
            ShowScan(false);
            if (added)
            {
                QuiltRequested?.Invoke();
            }
        };
        State.Changed += Refresh;
        RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => Refresh());
    }

    private void Refresh()
    {
        if (Visibility != Visibility.Visible || State.Planning)
        {
            return;
        }
        var used = State.Cuts.ToDictionary(c => c.FabricId, c => c.UsedFraction);
        var key = string.Join('|', State.Project.Fabrics.Select(f => $"{f with { Photo = null }}{used.GetValueOrDefault(f.Id):0.00}")) + State.Project.Inches;
        if (key == _shown)
        {
            return;
        }
        _shown = key;
        var area = State.Project.Fabrics.Sum(f => f.Area) / 10_000;
        Summary.Text = State.Project.Fabrics.Count == 0
            ? "Add the leftover cloth you have. The quilt is planned from these pieces only."
            : $"{State.Project.Fabrics.Count} pieces, {(State.Project.Inches ? $"{area * 1.196:0.0} square yards" : $"{area:0.0} square metres")} in all. Tap one to change it.";
        List.ItemsSource = State.Project.Fabrics.Select(f => Card(f, used.GetValueOrDefault(f.Id))).ToList();
    }

    private Button Card(Fabric fabric, double used)
    {
        var swatch = new ClothCanvas { Swatch = true, Height = 118 };
        swatch.Show(fabric);
        var text = new StackPanel { Padding = new Thickness(12, 10, 12, 12) };
        text.Children.Add(new TextBlock { Text = fabric.Name, Style = Resource("StrongText"), TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap });
        text.Children.Add(new TextBlock { Text = State.Size(fabric.Width, fabric.Height), Style = Resource("QuietText") });
        text.Children.Add(new TextBlock { Text = used > 0 ? $"{used:P0} used" : "Not used yet", Style = Resource("QuietText") });

        var card = new StackPanel { Children = { swatch, text } };
        var button = new Button
        {
            Content = card, Padding = new Thickness(0), CornerRadius = new CornerRadius(6),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Top,
            Background = (Brush)Application.Current.Resources["SheetBrush"], BorderThickness = new Thickness(0),
        };
        AutomationProperties.SetName(button, $"{fabric.Name}, edit");
        button.Click += async (_, _) => await Edit(fabric);
        return button;
    }

    private static Style Resource(string key) => (Style)Application.Current.Resources[key];

    private async void OnAdd(object sender, RoutedEventArgs e) =>
        await Edit(new Fabric(Guid.NewGuid().ToString("N"), "", 0xE8447A, 0xFFFFFF, Print.Solid, 50, 40), isNew: true);

    private async Task Edit(Fabric fabric, bool isNew = false)
    {
        var dialog = new FabricDialog(fabric, isNew) { XamlRoot = XamlRoot };
        var choice = await dialog.ShowAsync();
        if (choice == ContentDialogResult.Primary)
        {
            State.SaveFabric(dialog.Result);
        }
        else if (choice == ContentDialogResult.Secondary)
        {
            State.RemoveFabric(fabric.Id);
        }
    }

    private void OnPhoto(object sender, RoutedEventArgs e) => ShowScan(true);

    private void ShowScan(bool open)
    {
        Scan.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        Basket.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnQuilt(object sender, RoutedEventArgs e) => QuiltRequested?.Invoke();
}
