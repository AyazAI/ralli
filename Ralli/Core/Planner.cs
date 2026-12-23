namespace Ralli.Core;

/// <summary>
/// Decides which scrap each patch comes from. A choice is only ever accepted if every patch can really be cut
/// from that scrap. Runs in small steps so the quilt can be shown while it improves, even on one thread.
/// </summary>
public sealed class Planner
{
    private const int None = -1;

    private readonly QuiltSpec _spec;
    private readonly Pattern _pattern;
    private readonly Fabric[] _fabrics;
    private readonly OkLab[] _colors;
    private readonly Random _random;
    private readonly double[] _cutSides;      // distinct cut kinds: side of the square to cut
    private readonly bool[] _cutSlices;
    private readonly int[] _patchCut;         // cut kind per patch in a block
    private readonly int[][] _roleDemand;     // [role][cut kind] patches wanted by one block
    private readonly int[][] _rolePatches;
    private readonly (int A, int B)[] _touchingRoles;
    private readonly int[] _group;            // [block * roles + role] fabric index or None
    private readonly int[][] _load;           // [fabric][cut kind] patches taken
    private readonly Dictionary<long, bool>[] _fits;
    private readonly int _totalSteps;
    private int _step;
    private double _score;
    private int[] _best;
    private double _bestScore;

    public Planner(IReadOnlyList<Fabric> fabrics, QuiltSpec spec, int seed = 1, int? steps = null)
    {
        _spec = spec;
        _pattern = Patterns.Get(spec.PatternId);
        _fabrics = [.. fabrics];
        _colors = [.. _fabrics.Select(f => OkLab.FromRgb(f.Color))];
        _random = new Random(seed);

        var cell = spec.BlockCm / _pattern.Grid;
        var kinds = _pattern.Patches.Select(p => (p.Size, p.IsTriangle)).Distinct().ToList();
        _cutSides = [.. kinds.Select(k => CutPacker.CutSide(k.Size * cell, spec.SeamCm, k.IsTriangle))];
        _cutSlices = [.. kinds.Select(k => k.IsTriangle)];
        _patchCut = [.. _pattern.Patches.Select(p => kinds.IndexOf((p.Size, p.IsTriangle)))];
        _rolePatches = [.. Enumerable.Range(0, _pattern.Roles)
            .Select(role => Enumerable.Range(0, _pattern.Patches.Length).Where(i => _pattern.Patches[i].Role == role).ToArray())];
        _roleDemand = [.. _rolePatches.Select(patches =>
            Enumerable.Range(0, kinds.Count).Select(kind => patches.Count(i => _patchCut[i] == kind)).ToArray())];
        _touchingRoles = FindTouchingRoles(_pattern);

        _group = new int[Blocks * _pattern.Roles];
        Array.Fill(_group, None);
        _load = [.. _fabrics.Select(_ => new int[kinds.Count])];
        _fits = [.. _fabrics.Select(_ => new Dictionary<long, bool>())];
        _totalSteps = steps ?? Math.Clamp(_group.Length * 900, 12_000, 60_000);

        Seed();
        _score = Score();
        _best = [.. _group];
        _bestScore = _score;
    }

    public int Blocks => _spec.Columns * _spec.Rows;
    public bool Done => _fabrics.Length == 0 || _step >= _totalSteps;
    public double Progress => Done ? 1 : (double)_step / _totalSteps;

    public static PlanResult Solve(IReadOnlyList<Fabric> fabrics, QuiltSpec spec, int seed = 1, int? steps = null)
    {
        var planner = new Planner(fabrics, spec, seed, steps);
        while (!planner.Done)
        {
            planner.Step(1000);
        }
        return planner.Finish();
    }

    /// <summary>Simulated annealing: try a change, keep it if the quilt looks better or, early on, sometimes even if not.</summary>
    public void Step(int count)
    {
        for (var i = 0; i < count && !Done; i++, _step++)
        {
            var temperature = 0.6 * Math.Pow(0.01, Progress);
            var a = _random.Next(_group.Length);
            int previousA = _group[a], b = None, previousB = None;

            if (_random.NextDouble() < 0.4)
            {
                b = _random.Next(_group.Length);
                previousB = _group[b];
                if (previousA == previousB || !TryAssign((a, previousB), (b, previousA)))
                {
                    continue;
                }
            }
            else
            {
                var next = _random.Next(_fabrics.Length);
                if (next == previousA || !TryAssign((a, next)))
                {
                    continue;
                }
            }

            var score = Score();
            if (score >= _score || _random.NextDouble() < Math.Exp((score - _score) / temperature))
            {
                _score = score;
                if (score > _bestScore + 1e-9)
                {
                    _bestScore = score;
                    _group.CopyTo(_best, 0);
                }
            }
            else
            {
                Set(a, previousA);
                if (b != None)
                {
                    Set(b, previousB);
                }
            }
        }
    }

    /// <summary>The arrangement right now, for drawing while the planner is still working.</summary>
    public string?[] Snapshot() => ToPatches(Done ? _best : _group);

    public PlanResult Finish()
    {
        for (var g = 0; g < _group.Length; g++)
        {
            Set(g, None);
        }
        for (var g = 0; g < _group.Length; g++)
        {
            Set(g, _best[g]);
        }

        var patches = ToPatches(_group);
        PatchInLeftovers(patches);
        var cuts = _fabrics.Select((fabric, i) => CutPacker.Pack(fabric, Demand(_load[i]))!).Where(c => c.Placements.Length > 0).ToArray();
        return new PlanResult(patches, cuts, patches.Count(p => p is null));
    }

    /// <summary>When no single scrap can supply a whole colour of a block, fill it patch by patch, nearest tone first.</summary>
    private void PatchInLeftovers(string?[] patches)
    {
        for (var g = 0; g < _group.Length; g++)
        {
            if (_group[g] != None)
            {
                continue;
            }
            int block = g / _pattern.Roles, role = g % _pattern.Roles;
            var order = Enumerable.Range(0, _fabrics.Length)
                .OrderBy(f => Math.Abs(_colors[f].L - _pattern.RoleTone[role])).ToArray();
            foreach (var patch in _rolePatches[role])
            {
                var kind = _patchCut[patch];
                foreach (var f in order)
                {
                    _load[f][kind]++;
                    if (Fits(f))
                    {
                        patches[block * _pattern.Patches.Length + patch] = _fabrics[f].Id;
                        break;
                    }
                    _load[f][kind]--;
                }
            }
        }
    }

    private void Seed()
    {
        for (var g = 0; g < _group.Length; g++)
        {
            var tone = _pattern.RoleTone[g % _pattern.Roles];
            foreach (var f in Enumerable.Range(0, _fabrics.Length).OrderBy(f => Math.Abs(_colors[f].L - tone) + 0.3 * _random.NextDouble()))
            {
                if (TryAssign((g, f)))
                {
                    break;
                }
            }
        }
    }

    private bool TryAssign(params ReadOnlySpan<(int Group, int Fabric)> changes)
    {
        Span<int> previous = stackalloc int[changes.Length];
        for (var i = 0; i < changes.Length; i++)
        {
            previous[i] = _group[changes[i].Group];
            Set(changes[i].Group, None);
        }
        foreach (var (group, fabric) in changes)
        {
            Set(group, fabric);
        }

        var fits = true;
        foreach (var (_, fabric) in changes)
        {
            fits &= fabric == None || Fits(fabric);
        }
        if (!fits)
        {
            for (var i = 0; i < changes.Length; i++)
            {
                Set(changes[i].Group, previous[i]);
            }
        }
        return fits;
    }

    private void Set(int group, int fabric)
    {
        var demand = _roleDemand[group % _pattern.Roles];
        if (_group[group] is var old and not None)
        {
            for (var k = 0; k < demand.Length; k++)
            {
                _load[old][k] -= demand[k];
            }
        }
        _group[group] = fabric;
        if (fabric != None)
        {
            for (var k = 0; k < demand.Length; k++)
            {
                _load[fabric][k] += demand[k];
            }
        }
    }

    private bool Fits(int fabric)
    {
        long key = 0;
        foreach (var count in _load[fabric])
        {
            key = key << 16 | (uint)count;
        }
        if (!_fits[fabric].TryGetValue(key, out var fits))
        {
            _fits[fabric][key] = fits = CutPacker.Pack(_fabrics[fabric], Demand(_load[fabric])) is not null;
        }
        return fits;
    }

    private (double, int, bool)[] Demand(int[] load) =>
        [.. load.Select((count, k) => (_cutSides[k], _cutSlices[k] ? (count + 1) / 2 : count, _cutSlices[k]))];

    private double Score()
    {
        double score = 0;
        int roles = _pattern.Roles, columns = _spec.Columns, rows = _spec.Rows;
        for (var block = 0; block < Blocks; block++)
        {
            var start = block * roles;
            for (var role = 0; role < roles; role++)
            {
                var f = _group[start + role];
                if (f == None)
                {
                    score -= 4 * _rolePatches[role].Length;
                    continue;
                }
                score -= 1.5 * Math.Abs(_colors[f].L - _pattern.RoleTone[role]);

                // Matching blocks across the middle is what makes a scrap quilt look planned.
                int row = block / columns, column = block % columns;
                var across = (row * columns + columns - 1 - column) * roles + role;
                var down = ((rows - 1 - row) * columns + column) * roles + role;
                score += (_group[across] == f ? 0.35 : 0) + (_group[down] == f ? 0.35 : 0);

                // Neighbouring blocks in the same cloth blur together.
                if (column > 0 && _group[start - roles + role] == f)
                {
                    score -= 0.12;
                }
                if (row > 0 && _group[start - columns * roles + role] == f)
                {
                    score -= 0.12;
                }
            }
            foreach (var (a, b) in _touchingRoles)
            {
                int fa = _group[start + a], fb = _group[start + b];
                if (fa != None && fb != None)
                {
                    score += 3 * Math.Min(_colors[fa].Distance(_colors[fb]), 0.4);
                }
            }
        }
        foreach (var load in _load)
        {
            if (load.Any(count => count > 0))
            {
                score += 0.5;
            }
        }
        return score;
    }

    private string?[] ToPatches(int[] groups)
    {
        var patches = new string?[Blocks * _pattern.Patches.Length];
        for (var i = 0; i < patches.Length; i++)
        {
            var patch = _pattern.Patches[i % _pattern.Patches.Length];
            var f = groups[i / _pattern.Patches.Length * _pattern.Roles + patch.Role];
            patches[i] = f == None ? null : _fabrics[f].Id;
        }
        return patches;
    }

    private static (int, int)[] FindTouchingRoles(Pattern pattern)
    {
        var owners = new HashSet<int>[pattern.Grid, pattern.Grid];
        foreach (var p in pattern.Patches)
        {
            for (var y = p.Y; y < p.Y + p.Size; y++)
            {
                for (var x = p.X; x < p.X + p.Size; x++)
                {
                    (owners[x, y] ??= []).Add(p.Role);
                }
            }
        }
        var pairs = new HashSet<(int, int)>();
        for (var y = 0; y < pattern.Grid; y++)
        {
            for (var x = 0; x < pattern.Grid; x++)
            {
                HashSet<int> near = [.. owners[x, y]];
                if (x > 0) near.UnionWith(owners[x - 1, y]);
                if (y > 0) near.UnionWith(owners[x, y - 1]);
                foreach (var a in near)
                {
                    foreach (var b in near.Where(b => b > a))
                    {
                        pairs.Add((a, b));
                    }
                }
            }
        }
        return [.. pairs];
    }
}

public sealed record PlanResult(string?[] Patches, FabricCuts[] Cuts, int Missing);

public static class QuiltSizer
{
    /// <summary>The largest quilt, in whole blocks, that these scraps can fill completely.</summary>
    public static QuiltSpec Largest(IReadOnlyList<Fabric> fabrics, QuiltSpec spec, int maxSide = 9)
    {
        var best = spec with { Columns = 1, Rows = 1 };
        var sizes = from columns in Enumerable.Range(1, maxSide)
                    from rows in Enumerable.Range(columns, maxSide - columns + 1)
                    where rows <= Math.Ceiling(columns * 1.5)
                    orderby columns * rows, rows - columns
                    select spec with { Columns = columns, Rows = rows };
        var misses = 0;
        foreach (var size in sizes)
        {
            if (Planner.Solve(fabrics, size, steps: 0).Missing == 0)
            {
                best = size;
                misses = 0;
            }
            else if (++misses == 3)
            {
                break;
            }
        }
        return best;
    }

    /// <summary>Rebuilds the cutting layout from a saved arrangement.</summary>
    public static FabricCuts[] Cuts(Project project)
    {
        var pattern = Patterns.Get(project.Spec.PatternId);
        var cell = project.Spec.BlockCm / pattern.Grid;
        return [.. from fabric in project.Fabrics
                   let demand = project.Assignment
                       .Select((id, i) => (id, Patch: pattern.Patches[i % pattern.Patches.Length]))
                       .Where(p => p.id == fabric.Id)
                       .GroupBy(p => (p.Patch.Size, p.Patch.IsTriangle))
                       .Select(g => (CutPacker.CutSide(g.Key.Size * cell, project.Spec.SeamCm, g.Key.IsTriangle),
                           g.Key.IsTriangle ? (g.Count() + 1) / 2 : g.Count(), g.Key.IsTriangle))
                       .ToArray()
                   where demand.Length > 0
                   let cuts = CutPacker.Pack(fabric, demand)
                   where cuts is not null
                   select cuts];
    }
}
