using Ralli.Core;

namespace Ralli.Views;

public sealed partial class FabricDialog : ContentDialog
{
    private readonly Fabric _original;
    private readonly bool _inches = AppState.Current.Project.Inches;
    private readonly bool _ready;

    public FabricDialog(Fabric fabric, bool isNew)
    {
        InitializeComponent();
        _original = fabric;
        Title = new TextBlock { Text = isNew ? "Add a scrap" : "Change this scrap", FontFamily = (FontFamily)Application.Current.Resources["TitleFont"] };
        if (!isNew)
        {
            SecondaryButtonText = "Remove";
        }
        NameBox.Text = fabric.Name;
        var unit = _inches ? 2.54 : 1;
        foreach (var (box, header, cm) in new[] { (WidthBox, "Width", fabric.Width), (HeightBox, "Height", fabric.Height) })
        {
            box.Header = $"{header} ({(_inches ? "in" : "cm")})";
            (box.Minimum, box.Maximum, box.SmallChange) = (1, 400, 1);
            box.Value = Math.Round(cm / unit, 1);
        }
        Fill(Colors, fabric.Color);
        Fill(Accents, fabric.Accent);
        PrintBox.ItemsSource = Enum.GetNames<Print>();
        PrintBox.SelectedIndex = (int)fabric.Print;
        if (fabric.Photo is not null)
        {
            // The photo shows the real colours, so there is nothing to choose.
            ColorPanel.Visibility = Visibility.Collapsed;
        }
        _ready = true;
        ShowPreview();
    }

    public Fabric Result
    {
        get
        {
            var unit = _inches ? 2.54 : 1;
            var color = Chosen(Colors, _original.Color);
            return _original with
            {
                Name = NameBox.Text.Trim() is { Length: > 0 } name ? name : $"{Palette.Nearest(color)} scrap",
                Color = color,
                Accent = Chosen(Accents, _original.Accent),
                Print = (Print)Math.Max(0, PrintBox.SelectedIndex),
                Width = double.IsNaN(WidthBox.Value) ? _original.Width : WidthBox.Value * unit,
                Height = double.IsNaN(HeightBox.Value) ? _original.Height : HeightBox.Value * unit,
            };
        }
    }

    private static uint Chosen(GridView grid, uint fallback) => grid.SelectedItem is FrameworkElement { Tag: uint rgb } ? rgb : fallback;

    private static void Fill(GridView grid, uint selected)
    {
        var colors = Palette.Colors.ToList();
        if (colors.All(c => c.Rgb != selected))
        {
            colors.Add((selected, "Current colour"));
        }
        foreach (var (rgb, name) in colors)
        {
            var chip = new Border
            {
                Width = 34, Height = 34, CornerRadius = new CornerRadius(4), Tag = rgb, BorderThickness = new Thickness(1),
                BorderBrush = (Brush)Application.Current.Resources["LineBrush"],
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)),
            };
            AutomationProperties.SetName(chip, name);
            ToolTipService.SetToolTip(chip, name);
            grid.Items.Add(chip);
            if (rgb == selected)
            {
                grid.SelectedItem = chip;
            }
        }
    }

    private void OnColorChanged(object sender, SelectionChangedEventArgs e) => ShowPreview();

    private void OnPrintChanged(object sender, SelectionChangedEventArgs e) => ShowPreview();

    private void ShowPreview()
    {
        if (_ready)
        {
            AccentPanel.Visibility = Result.Print == Print.Solid ? Visibility.Collapsed : Visibility.Visible;
            Preview.Show(Result);
        }
    }
}
