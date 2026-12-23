using Ralli.Core;

namespace Ralli.Views;

/// <summary>One step at a time, with a button big enough to hit with a thimble on.</summary>
public sealed partial class SewView : UserControl
{
    private static AppState State => AppState.Current;
    private List<SewingStep> _steps = [];

    public SewView()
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
        var project = State.Project;
        var ready = !State.Planning && State.Cuts.Length > 0 && State.Missing == 0;
        NextButton.IsEnabled = ready;
        if (!ready)
        {
            BlockCanvas.Visibility = Cloth.Visibility = Map.Visibility = Visibility.Collapsed;
            Counter.Text = "";
            Progress.Value = 0;
            StepTitle.Text = State.Planning ? "Still planning the quilt" : "Nothing to sew yet";
            StepDetail.Text = State.Planning ? "The sewing steps appear here in a moment." : "Some patches still have no cloth. Add a scrap or choose a smaller quilt, and the steps appear here.";
            NextButton.Content = "Done, next step";
            BackButton.IsEnabled = false;
            return;
        }

        _steps = Sewing.Steps(project, State.Cuts, State.Length);
        var done = project.DoneSteps.ToHashSet();
        var index = _steps.FindIndex(s => !done.Contains(s.Id));
        var finished = index < 0;
        var step = _steps[finished ? ^1 : index];

        Counter.Text = finished ? $"All {_steps.Count} steps done" : $"Step {index + 1} of {_steps.Count}";
        Progress.Maximum = _steps.Count;
        Progress.Value = finished ? _steps.Count : index;
        StepTitle.Text = finished ? "Your quilt is finished" : step.Title;
        StepDetail.Text = finished ? "Every scrap has found its place. Go and show someone." : step.Detail;
        NextButton.Content = finished ? "Start again" : step.Kind == StepKind.Finish ? "Finish the quilt" : "Done, next step";
        BackButton.IsEnabled = index != 0;

        var isBlock = step.Kind == StepKind.Block && !finished;
        BlockCanvas.Visibility = isBlock ? Visibility.Visible : Visibility.Collapsed;
        Cloth.Visibility = step.Kind == StepKind.Cut ? Visibility.Visible : Visibility.Collapsed;
        Map.Visibility = step.Kind == StepKind.Cut ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumn(Map, isBlock ? 1 : 0);
        Grid.SetColumnSpan(Map, isBlock ? 1 : 2);
        Grid.SetColumnSpan(Cloth, 2);

        if (step.Kind == StepKind.Cut)
        {
            Cloth.Show(project.Fabrics.First(f => f.Id == step.FabricId), State.Cuts.First(c => c.FabricId == step.FabricId));
            return;
        }
        Map.FocusBlock = isBlock ? step.Block : -1;
        Map.Show(project.Fabrics, project.Spec, project.Assignment, animate: false);
        if (isBlock)
        {
            BlockCanvas.FocusBlock = step.Block;
            BlockCanvas.Show(project.Fabrics, project.Spec, project.Assignment, animate: false);
        }
    }

    private void OnNext(object sender, RoutedEventArgs e)
    {
        var next = _steps.FirstOrDefault(s => !State.Project.DoneSteps.Contains(s.Id));
        if (next is null)
        {
            foreach (var step in _steps.SkipLast(1))
            {
                State.Project.DoneSteps.Remove(step.Id);
            }
            State.SetStepDone(_steps[^1].Id, false);
        }
        else
        {
            State.SetStepDone(next.Id, true);
        }
    }

    private void OnBack(object sender, RoutedEventArgs e)
    {
        if (_steps.LastOrDefault(s => State.Project.DoneSteps.Contains(s.Id)) is { } last)
        {
            State.SetStepDone(last.Id, false);
        }
    }
}
