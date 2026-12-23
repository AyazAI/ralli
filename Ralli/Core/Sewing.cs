namespace Ralli.Core;

public enum StepKind { Cut, Block, Row, Finish }

/// <summary>One thing to do at the table. Id stays the same across launches so progress can be saved.</summary>
public sealed record SewingStep(string Id, StepKind Kind, int Block, string Title, string Detail, string? FabricId = null);

public static class Sewing
{
    public static List<SewingStep> Steps(Project project, FabricCuts[] cuts, Func<double, string> length)
    {
        var spec = project.Spec;
        var pattern = Patterns.Get(spec.PatternId);
        var steps = new List<SewingStep>();
        foreach (var cut in cuts)
        {
            var fabric = project.Fabrics.First(f => f.Id == cut.FabricId);
            steps.Add(new($"cut-{fabric.Id}", StepKind.Cut, -1, $"Cut {fabric.Name}", Describe(cut, length), fabric.Id));
        }

        var single = spec.Columns * spec.Rows == 1;
        var triangles = pattern.Patches.Any(p => p.IsTriangle);
        for (var block = 0; block < spec.Columns * spec.Rows; block++)
        {
            var detail = (triangles ? "Sew each pair of triangles along the long edge and press flat. " : "")
                + $"Sew the pieces into {pattern.Grid} rows, then join the rows. Seam: {length(spec.SeamCm)}. "
                + $"The block should measure {length(spec.BlockCm + 2 * spec.SeamCm)} square{(single ? "" : " before joining")}.";
            steps.Add(new($"block-{block}", StepKind.Block, block,
                single ? "Sew the block" : $"Sew block {block + 1}: row {block / spec.Columns + 1}, column {block % spec.Columns + 1}", detail));
        }
        for (var row = 0; row < spec.Rows && spec.Columns > 1; row++)
        {
            steps.Add(new($"row-{row}", StepKind.Row, row * spec.Columns, $"Join the {spec.Columns} blocks of row {row + 1}",
                "Match the seams, pin them, sew, and press the seams of alternate rows in opposite directions."));
        }
        steps.Add(new("finish", StepKind.Finish, -1, spec.Rows > 1 ? "Join the rows and stitch the layers" : "Stitch the layers",
            (spec.Rows > 1 ? "Sew the rows together. " : "") + $"Lay the top over old cloth and a backing of at least {length(spec.WidthCm + 10)} × {length(spec.HeightCm + 10)}, "
            + "then hold the layers with long lines of running stitch, as ralli makers do. Fold the edges in to finish. The pointed border in the picture is extra: cut it from any cloth you have left."));
        return steps;
    }

    public static string Describe(FabricCuts cut, Func<double, string> length) =>
        string.Join("  ", cut.Placements.GroupBy(p => (p.Side, p.SliceDiagonally)).Select(g =>
            $"{g.Count()} {(g.Count() == 1 ? "square" : "squares")} of {length(g.Key.Side)}"
            + (g.Key.SliceDiagonally ? ", each sliced corner to corner." : ".")));
}
