namespace Ralli;

public sealed partial class MainPage : Page
{
    public MainPage()
    {
        InitializeComponent();
        UnitSwitch.IsOn = AppState.Current.Project.Inches;
        Scraps.QuiltRequested += () => QuiltTab.IsChecked = true;
        Quilt.CutRequested += () => CutTab.IsChecked = true;
        Cut.SewRequested += () => SewTab.IsChecked = true;
        QuiltTab.IsChecked = true;
        Loaded += (_, _) =>
        {
            if (AppState.Current.Project.Assignment.Length == 0)
            {
                AppState.Current.Plan();
            }
        };
    }

    private void OnTabChecked(object sender, RoutedEventArgs e)
    {
        var chosen = int.Parse((string)((FrameworkElement)sender).Tag);
        FrameworkElement[] views = [Scraps, Quilt, Cut, Sew];
        for (var i = 0; i < views.Length; i++)
        {
            views[i].Visibility = i == chosen ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void OnUnitToggled(object sender, RoutedEventArgs e) => AppState.Current.SetInches(UnitSwitch.IsOn);
}
