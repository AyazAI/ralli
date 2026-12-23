using Ralli.Core;
using Ralli.Drawing;

namespace Ralli.Views;

public sealed partial class QuiltView : UserControl
{
    private const double NarrowWidth = 820;
    private static readonly double[] MetricBlocks = [10, 12, 15, 20, 24, 30, 36];
    private static readonly double[] InchBlocks = [.. new[] { 4, 5, 6, 8, 9, 10, 12, 14 }.Select(inches => inches * 2.54)];
    private static AppState State => AppState.Current;

    private double[] _blockSizes = [];
    private bool _filling;
    private string _patternShown = "";
    private bool _drawn;

    public event Action? CutRequested;

    public QuiltView()
    {
        InitializeComponent();
        ColumnsBox.ItemsSource = RowsBox.ItemsSource = Enumerable.Range(1, 9).ToList();
        SizeChanged += (_, _) => Arrange();
        State.Changed += Refresh;
        RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => Refresh());
    }

    private void Arrange()
    {
        var narrow = ActualWidth < NarrowWidth;
        SideColumn.Width = new GridLength(narrow ? 0 : 340);
        Grid.SetColumn(Side, narrow ? 0 : 1);
        Grid.SetRow(Side, narrow ? 1 : 0);
        Grid.SetColumnSpan(Side, narrow ? 2 : 1);
        Grid.SetColumnSpan(CanvasFrame, narrow ? 2 : 1);
        CanvasFrame.Height = Math.Max(260, narrow ? Math.Min(ActualWidth * 1.15, ActualHeight * (Heading.Visibility == Visibility.Visible ? 0.62 : 0.5)) : ActualHeight - 40);
    }

    private void Refresh()
    {
        if (Visibility != Visibility.Visible)
        {
            return;
        }
        var project = State.Project;
        var spec = project.Spec;
        Canvas.Show(project.Fabrics, spec, project.Assignment, animate: !_drawn || State.Planning || Canvas.SelectedPatch >= 0);
        _drawn = true;

        SizeText.Text = State.Size(spec.WidthCm, spec.HeightCm);
        Progress.Value = State.PlanProgress;
        Progress.Opacity = State.Planning ? 1 : 0;
        var missing = State.Missing;
        StatusText.Text = project.Fabrics.Count == 0 ? "Add some scraps to begin."
            : State.Planning ? "Trying your scraps in every place they fit."
            : missing > 0 ? $"You need cloth for {missing} more {(missing == 1 ? "patch" : "patches")}. Add a scrap or make the quilt smaller."
            : $"Every patch fits, from {State.Cuts.Length} of your {project.Fabrics.Count} scraps. Tap a patch to swap its cloth.";
        CutButton.IsEnabled = !State.Planning && State.Cuts.Length > 0;
        if (State.Planning && SwapPanel.Visibility == Visibility.Visible)
        {
            CloseSwap();
        }

        _filling = true;
        ColumnsBox.SelectedItem = spec.Columns;
        RowsBox.SelectedItem = spec.Rows;
        double[] sizes = [.. (project.Inches ? InchBlocks : MetricBlocks).Append(spec.BlockCm).DistinctBy(State.Length).Order()];
        if (!sizes.SequenceEqual(_blockSizes) || (string?)BlockBox.Items.FirstOrDefault() != State.Length(sizes[0]))
        {
            _blockSizes = sizes;
            BlockBox.Items.Clear();
            foreach (var size in sizes)
            {
                BlockBox.Items.Add(State.Length(size));
            }
        }
        BlockBox.SelectedIndex = Array.FindIndex(_blockSizes, size => State.Length(size) == State.Length(spec.BlockCm));
        _filling = false;

        if (_patternShown != spec.PatternId)
        {
            _patternShown = spec.PatternId;
            var pattern = Patterns.Get(spec.PatternId);
            PatternNote.Text = $"{pattern.Name}. {pattern.Note}";
            PatternList.ItemsSource = Patterns.All.Select(PatternButton).ToList();
        }
    }

    private static readonly Fabric[] ThumbnailCloth =
    [
        new("0", "", 0x1B2A6B, 0, Print.Solid, 1, 1), new("1", "", 0xFFFFFF, 0, Print.Solid, 1, 1), new("2", "", 0xF0A202, 0, Print.Solid, 1, 1),
    ];

    private Button PatternButton(Pattern pattern)
    {
        var picture = new QuiltCanvas { Width = 44, Height = 44, ZoomToFocus = true, FocusBlock = 0, ShowStitching = false, IsHitTestVisible = false };
        picture.Show(ThumbnailCloth, new QuiltSpec(pattern.Id, 1, 1, 24, 0.75), [.. pattern.Patches.Select(p => p.Role.ToString())], animate: false);
        var chosen = pattern.Id == State.Project.Spec.PatternId;
        var button = new Button
        {
            Content = picture, Padding = new Thickness(0), Width = 52, Height = 52, CornerRadius = new CornerRadius(4),
            Background = (Brush)Application.Current.Resources["SheetBrush"],
            BorderThickness = new Thickness(chosen ? 3 : 1),
            BorderBrush = (Brush)Application.Current.Resources[chosen ? "MadderBrush" : "LineBrush"],
        };
        AutomationProperties.SetName(button, chosen ? $"{pattern.Name}, chosen" : pattern.Name);
        ToolTipService.SetToolTip(button, pattern.Name);
        button.Click += (_, _) => State.SetSpec(State.Project.Spec with { PatternId = pattern.Id });
        return button;
    }

    private void OnQuiltTapped(object sender, TappedRoutedEventArgs e)
    {
        var patch = Canvas.PatchAt(e.GetPosition(Canvas));
        if (State.Planning || patch < 0)
        {
            return;
        }
        Canvas.Select(patch);
        ShowSwap(patch);
    }

    private void ShowSwap(int patch)
    {
        var current = State.Project.Fabrics.FirstOrDefault(f => f.Id == State.Project.Assignment[patch]);
        var others = State.Alternatives(patch);
        SwapTitle.Text = current?.Name ?? "No cloth yet";
        SwapNote.Text = others.Count > 0
            ? "Change these patches to another scrap. Only cloth with enough left is shown."
            : "No other scrap has enough cloth left for these patches.";
        SwapList.ItemsSource = others.Select(fabric =>
        {
            var swatch = new ClothCanvas { Swatch = true, Width = 48, Height = 48 };
            swatch.Show(fabric);
            var button = new Button { Content = swatch, Padding = new Thickness(0), Width = 52, Height = 52, CornerRadius = new CornerRadius(4) };
            AutomationProperties.SetName(button, $"Use {fabric.Name}");
            ToolTipService.SetToolTip(button, fabric.Name);
            button.Click += (_, _) =>
            {
                State.Swap(patch, fabric.Id);
                ShowSwap(patch);
            };
            return button;
        }).ToList();
        SwapPanel.Visibility = Visibility.Visible;
        PlanPanel.Visibility = Visibility.Collapsed;
        Heading.Visibility = Visibility.Collapsed;
        Arrange();
    }

    private void CloseSwap()
    {
        Canvas.Select(-1);
        SwapPanel.Visibility = Visibility.Collapsed;
        PlanPanel.Visibility = Visibility.Visible;
        Heading.Visibility = Visibility.Visible;
        Arrange();
    }

    private void OnSwapDone(object sender, RoutedEventArgs e) => CloseSwap();

    private void OnSizeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_filling && ColumnsBox.SelectedItem is int columns && RowsBox.SelectedItem is int rows && BlockBox.SelectedIndex >= 0)
        {
            State.SetSpec(State.Project.Spec with { Columns = columns, Rows = rows, BlockCm = _blockSizes[BlockBox.SelectedIndex] });
        }
    }

    private void OnLargest(object sender, RoutedEventArgs e) => State.MakeLargest();

    private void OnAnother(object sender, RoutedEventArgs e) => State.Plan(newIdea: true);

    private void OnCut(object sender, RoutedEventArgs e) => CutRequested?.Invoke();
}
