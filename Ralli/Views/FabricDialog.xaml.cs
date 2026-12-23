using Ralli.Core;

namespace Ralli.Views;

public sealed partial class FabricDialog : ContentDialog
{
    private static readonly (uint Rgb, string Name)[] Palette =
    [
        (0xC4122F, "Red"), (0xF26A1B, "Orange"), (0xF0A202, "Mustard"), (0xF7DC5A, "Yellow"), (0x0B7A4B, "Green"), (0x8CBF3F, "Lime"),
        (0x1B2A6B, "Indigo"), (0x2D5FA8, "Blue"), (0x4FB3D9, "Sky"), (0x5B2A86, "Purple"), (0xE8447A, "Pink"), (0xF3B6C6, "Rose"),
        (0x6B3F24, "Brown"), (0xC9A27A, "Tan"), (0x1A1A1F, "Black"), (0x7C8293, "Grey"), (0xF6F3EA, "Cream"), (0xFFFFFF, "White"),
    ];

    private readonly Fabric _original;
    private readonly bool _inches = AppState.Current.Project.Inches;
    private readonly bool _ready;

    public FabricDialog(Fabric fabric, bool isNew)
    {
        InitializeComponent();
        _original = fabric;
        Title = isNew ? "Add a scrap" : "Change this scrap";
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
                Name = NameBox.Text.Trim() is { Length: > 0 } name ? name : $"{Palette.Where(p => p.Rgb == color).Select(p => p.Name).FirstOrDefault("New")} scrap",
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
        var colors = Palette.ToList();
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
