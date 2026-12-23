using Ralli.Core;

namespace Ralli.Tests;

public class PlannerTests
{
    private static readonly QuiltSpec Spec = new("pinwheel", 3, 4, 24, 0.75);

    private static IEnumerable<string> PatternIds => Patterns.All.Select(p => p.Id);

    [TestCaseSource(nameof(PatternIds))]
    public void Patches_cover_every_block_exactly_once(string id)
    {
        var pattern = Patterns.Get(id);
        pattern.Patches.Sum(p => p.Size * p.Size * (p.IsTriangle ? 0.5 : 1)).Should().Be(pattern.Grid * pattern.Grid);

        var points = from y in Enumerable.Range(0, pattern.Grid * 4) from x in Enumerable.Range(0, pattern.Grid * 4) select ((x + 0.3) / 4, (y + 0.45) / 4);
        points.Should().OnlyContain(point => pattern.Patches.Count(p => Contains(p, point.Item1, point.Item2)) == 1);
    }

    [TestCaseSource(nameof(PatternIds))]
    public void Every_patch_can_really_be_cut_from_its_scrap(string id)
    {
        var spec = Spec with { PatternId = id };
        var fabrics = Samples.Basket();
        var result = Planner.Solve(fabrics, spec, steps: 4000);

        foreach (var cuts in result.Cuts)
        {
            var fabric = fabrics.Single(f => f.Id == cuts.FabricId);
            var (width, height) = cuts.Rotated ? (fabric.Height, fabric.Width) : (fabric.Width, fabric.Height);
            cuts.Placements.Should().OnlyContain(p => p.X >= 0 && p.Y >= 0 && p.X + p.Side <= width + 1e-6 && p.Y + p.Side <= height + 1e-6);
            foreach (var (a, i) in cuts.Placements.Select((p, i) => (p, i)))
            {
                cuts.Placements.Skip(i + 1).Should().NotContain(b => Overlap(a, b));
            }
        }

        var pattern = Patterns.Get(id);
        foreach (var fabric in fabrics)
        {
            var patches = result.Patches.Select((f, i) => (f, Patch: pattern.Patches[i % pattern.Patches.Length])).Where(p => p.f == fabric.Id).ToList();
            var placed = result.Cuts.SingleOrDefault(c => c.FabricId == fabric.Id)?.Placements ?? [];
            placed.Count(p => !p.SliceDiagonally).Should().Be(patches.Count(p => !p.Patch.IsTriangle));
            placed.Count(p => p.SliceDiagonally).Should().Be((patches.Count(p => p.Patch.IsTriangle) + 1) / 2);
        }
    }

    [Test]
    public void Sample_basket_fills_the_default_quilt()
    {
        var result = Planner.Solve(Samples.Basket(), new Project().Spec);
        result.Missing.Should().Be(0);
    }

    [Test]
    public void Same_scraps_and_seed_give_the_same_quilt() =>
        Planner.Solve(Samples.Basket(), Spec, 7, 3000).Patches.Should().Equal(Planner.Solve(Samples.Basket(), Spec, 7, 3000).Patches);

    [Test]
    public void Missing_patches_are_reported_not_hidden()
    {
        var result = Planner.Solve([new("a", "Tiny", 0xFF0000, 0, Print.Solid, 20, 20)], Spec);
        result.Patches.Count(p => p is null).Should().Be(result.Missing).And.BeGreaterThan(0);
        result.Cuts.Should().ContainSingle();
    }

    [Test]
    public void No_scraps_gives_an_empty_quilt() => Planner.Solve([], Spec).Missing.Should().Be(3 * 4 * 8);

    [TestCaseSource(nameof(PatternIds))]
    public void Largest_quilt_is_complete_and_bigger_ones_were_tried(string id)
    {
        var spec = QuiltSizer.Largest(Samples.Basket(), Spec with { PatternId = id });
        Planner.Solve(Samples.Basket(), spec, steps: 0).Missing.Should().Be(0);
        (spec.Columns * spec.Rows).Should().BeGreaterThan(6);
    }

    [Test]
    public void Triangles_get_the_quilters_seven_eighths_inch() =>
        (CutPacker.CutSide(4 * 2.54, 0.25 * 2.54, triangle: true) / 2.54).Should().BeApproximately(4.875, 0.025);

    [Test]
    public void Cutting_layout_can_be_rebuilt_from_a_saved_quilt()
    {
        var result = Planner.Solve(Samples.Basket(), Spec, steps: 2000);
        var project = new Project { Fabrics = Samples.Basket(), Spec = Spec, Assignment = result.Patches };
        QuiltSizer.Cuts(project).Should().BeEquivalentTo(result.Cuts);
    }

    private static bool Overlap(CutPlacement a, CutPlacement b) =>
        a.X + a.Side > b.X + 1e-6 && b.X + b.Side > a.X + 1e-6 && a.Y + a.Side > b.Y + 1e-6 && b.Y + b.Side > a.Y + 1e-6;

    private static bool Contains(Patch p, double px, double py)
    {
        double x = (px - p.X) / p.Size, y = (py - p.Y) / p.Size;
        return x is >= 0 and < 1 && y is >= 0 and < 1 && p.Shape switch
        {
            PieceShape.TriTopLeft => x + y < 1,
            PieceShape.TriBottomRight => x + y >= 1,
            PieceShape.TriTopRight => x >= y,
            PieceShape.TriBottomLeft => x < y,
            _ => true,
        };
    }
}

public class UnitsTests
{
    [TestCase(24, false, "24 cm")]
    [TestCase(14.56, false, "14.6 cm")]
    [TestCase(0.75, false, "0.75 cm")]
    [TestCase(2.54, true, "1 in")]
    [TestCase(12.4, true, "4⅞ in")]
    [TestCase(0.75, true, "¼ in")]
    [TestCase(0, true, "0 in")]
    public void Lengths_read_like_a_ruler(double cm, bool inches, string expected) => Units.Format(cm, inches).Should().Be(expected);

    [Test]
    public void Sizes_name_the_unit_once() => Units.Pair(96, 120, false).Should().Be("96 × 120 cm");

    [Test]
    public void Two_scraps_the_size_of_a_sheet_of_paper_make_one_block()
    {
        List<Fabric> fabrics = [new("a", "Red", 0xB71C2C, 0xB71C2C, Print.Solid, 29.5, 20.5), new("b", "Mustard", 0xE9A318, 0xE9A318, Print.Solid, 29.5, 20.5)];
        var spec = QuiltSizer.Largest(fabrics, new QuiltSpec("pinwheel", 3, 4, 20, 0.75));
        (spec.Columns, spec.Rows).Should().Be((1, 1));

        var result = Planner.Solve(fabrics, spec, steps: 500);
        result.Missing.Should().Be(0);
        result.Cuts.Should().HaveCount(2).And.OnlyContain(c => c.Placements.Length == 2 && Math.Abs(c.Placements[0].Side - 12.6) < 0.05);

        var project = new Project { Fabrics = fabrics, Spec = spec, Assignment = result.Patches };
        Sewing.Steps(project, result.Cuts, cm => Units.Format(cm, false)).Select(s => s.Title)
            .Should().Equal("Cut Red", "Cut Mustard", "Sew the block", "Stitch the layers");
    }
}
