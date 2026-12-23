using Ralli.Core;
using Ralli.Drawing;

namespace Ralli.Views;

public sealed partial class CutView : UserControl
{
    private static AppState State => AppState.Current;

    public event Action? SewRequested;

    public CutView()
    {
        InitializeComponent();
        State.Changed += Refresh;
        RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => Refresh());
    }

    private void Refresh()
    {
        if (Visibility != Visibility.Visible)
        {
            return;
        }
        SewButton.IsEnabled = !State.Planning && State.Cuts.Length > 0;
        if (State.Planning)
        {
            Summary.Text = "Still planning the quilt. The cutting layout appears here in a moment.";
            List.ItemsSource = null;
            return;
        }
        var fabrics = State.Project.Fabrics.ToDictionary(f => f.Id);
        var squares = State.Cuts.Sum(c => c.Placements.Length);
        Summary.Text = squares == 0
            ? "Plan a quilt first, and the cutting layout for each scrap appears here."
            : $"{squares} squares from {State.Cuts.Length} scraps. Sizes include a {State.Length(State.Project.Spec.SeamCm)} seam. "
              + "Every layout is in straight strips: cut the strips first, then the squares.";
        List.ItemsSource = State.Cuts.Select(cut => Card(fabrics[cut.FabricId], cut)).ToList();
    }

    private static Border Card(Fabric fabric, FabricCuts cut)
    {
        var drawing = new ClothCanvas { Height = 210 };
        drawing.Show(fabric, cut);
        var resources = Application.Current.Resources;
        return new Border
        {
            Style = (Style)resources["Sheet"],
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    drawing,
                    new TextBlock { Text = fabric.Name, Style = (Style)resources["StrongText"] },
                    new TextBlock { Text = Sewing.Describe(cut, State.Length), Style = (Style)resources["BodyText"] },
                    new TextBlock
                    {
                        Text = $"{State.Size(fabric.Width, fabric.Height)}, {cut.UsedFraction:P0} used",
                        Style = (Style)resources["QuietText"],
                    },
                },
            },
        };
    }

    private void OnSew(object sender, RoutedEventArgs e) => SewRequested?.Invoke();
}
