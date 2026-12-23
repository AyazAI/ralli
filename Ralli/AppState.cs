using System.Text.Json;
using System.Text.Json.Serialization;
using Ralli.Core;
using Windows.Storage;

namespace Ralli;

[JsonSerializable(typeof(Project))]
internal sealed partial class ProjectJson : JsonSerializerContext;

/// <summary>The one project on the table: scraps, quilt, cuts and sewing progress. Saved after every change.</summary>
public sealed class AppState
{
    private const string FilePath = "ralli-project.json";
    private DispatcherTimer? _planTimer;
    private Planner? _planner;
    private int _seed = 1;

    public static AppState Current { get; } = new();

    public Project Project { get; private set; } = new();
    public FabricCuts[] Cuts { get; private set; } = [];
    public bool Planning => _planner is not null;
    public double PlanProgress => _planner?.Progress ?? 1;
    public int Missing => Project.Assignment.Count(p => p is null);

    /// <summary>Raised on every change, including each frame while the planner works.</summary>
    public event Action? Changed;

    private AppState()
    {
        Project = Load() ?? new Project { Fabrics = Samples.Basket() };
        Cuts = QuiltSizer.Cuts(Project);
    }

    public string Length(double cm) => Units.Format(cm, Project.Inches);

    public string Size(double widthCm, double heightCm) => Units.Pair(widthCm, heightCm, Project.Inches);

    public void Plan(bool newIdea = false)
    {
        if (newIdea)
        {
            _seed++;
        }
        Project.DoneSteps.Clear();
        _planner = new Planner(Project.Fabrics, Project.Spec, _seed);
        Project.Assignment = _planner.Snapshot();
        if (_planTimer is null)
        {
            _planTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            _planTimer.Tick += (_, _) => ContinuePlanning();
        }
        _planTimer.Start();
        Changed?.Invoke();
    }

    private void ContinuePlanning()
    {
        if (_planner is not { } planner)
        {
            _planTimer?.Stop();
            return;
        }

        // A slice of work per tick keeps the page responsive in browsers, where there is only one thread.
        var until = Environment.TickCount64 + 18;
        while (!planner.Done && Environment.TickCount64 < until)
        {
            planner.Step(60);
        }
        if (planner.Done)
        {
            _planTimer?.Stop();
            _planner = null;
            var result = planner.Finish();
            Project.Assignment = result.Patches;
            Cuts = result.Cuts;
            Save();
        }
        else
        {
            Project.Assignment = planner.Snapshot();
        }
        Changed?.Invoke();
    }

    public void SetSpec(QuiltSpec spec)
    {
        if (spec != Project.Spec)
        {
            Project.Spec = spec;
            Plan();
        }
    }

    public void MakeLargest() => SetSpecAndPlan(QuiltSizer.Largest(Project.Fabrics, Project.Spec));

    private void SetSpecAndPlan(QuiltSpec spec)
    {
        Project.Spec = spec;
        Plan();
    }

    public void SaveFabric(Fabric fabric)
    {
        var index = Project.Fabrics.FindIndex(f => f.Id == fabric.Id);
        if (index < 0)
        {
            Project.Fabrics.Add(fabric);
        }
        else
        {
            Project.Fabrics[index] = fabric;
        }
        Plan();
    }

    /// <summary>Adds scraps from a photo. The made-up sample basket goes as soon as there is real cloth.</summary>
    public void AddScraps(IEnumerable<Fabric> scraps)
    {
        var samples = Samples.Basket().Select(f => f.Id).ToHashSet();
        Project.Fabrics.RemoveAll(f => samples.Contains(f.Id));
        Project.Fabrics.AddRange(scraps);
        // Start from a quilt these scraps can finish.
        Project.Spec = QuiltSizer.Largest(Project.Fabrics, Project.Spec with { BlockCm = Math.Min(Project.Spec.BlockCm, 20) });
        Plan();
    }

    public void RemoveFabric(string id)
    {
        Project.Fabrics.RemoveAll(f => f.Id == id);
        Plan();
    }

    /// <summary>Scraps that could supply every patch of this colour in this block without running short elsewhere.</summary>
    public List<Fabric> Alternatives(int patch) =>
        [.. Project.Fabrics.Where(f => f.Id != Project.Assignment[patch] && WithSwap(patch, f.Id) is not null)];

    public void Swap(int patch, string fabricId)
    {
        if (WithSwap(patch, fabricId) is { } swapped)
        {
            (Project.Assignment, Cuts) = swapped;
            Project.DoneSteps.Clear();
            Save();
            Changed?.Invoke();
        }
    }

    private (string?[] Patches, FabricCuts[] Cuts)? WithSwap(int patch, string fabricId)
    {
        var pattern = Patterns.Get(Project.Spec.PatternId);
        int start = patch / pattern.Patches.Length * pattern.Patches.Length, role = pattern.Patches[patch % pattern.Patches.Length].Role;
        var patches = (string?[])Project.Assignment.Clone();
        for (var i = 0; i < pattern.Patches.Length; i++)
        {
            if (pattern.Patches[i].Role == role)
            {
                patches[start + i] = fabricId;
            }
        }
        var trial = new Project { Fabrics = Project.Fabrics, Spec = Project.Spec, Assignment = patches };
        var cuts = QuiltSizer.Cuts(trial);
        return cuts.Length == patches.OfType<string>().Distinct().Count() ? (patches, cuts) : null;
    }

    public void SetStepDone(string id, bool done)
    {
        Project.DoneSteps.Remove(id);
        if (done)
        {
            Project.DoneSteps.Add(id);
        }
        Save();
        Changed?.Invoke();
    }

    public void SetInches(bool inches)
    {
        Project.Inches = inches;
        Save();
        Changed?.Invoke();
    }

    private static string StorePath => Path.Combine(ApplicationData.Current.LocalFolder.Path, FilePath);

    private static Project? Load()
    {
        try
        {
            var project = File.Exists(StorePath) ? JsonSerializer.Deserialize(File.ReadAllText(StorePath), ProjectJson.Default.Project) : null;
            var expected = project is null ? 0
                : project.Spec.Columns * project.Spec.Rows * Patterns.Get(project.Spec.PatternId).Patches.Length;
            if (project is not null && project.Assignment.Length != expected)
            {
                project.Assignment = [];
            }
            return project;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // A damaged save should not stop the app from opening.
            return null;
        }
    }

    private void Save()
    {
        try
        {
            File.WriteAllText(StorePath, JsonSerializer.Serialize(Project, ProjectJson.Default.Project));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Storage can be full or blocked in private browsing; the project stays usable in memory.
        }
    }
}
