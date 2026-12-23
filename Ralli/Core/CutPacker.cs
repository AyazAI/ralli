namespace Ralli.Core;

/// <summary>Lays squares out in straight strips, so every cut runs edge to edge and can be made with a ruler.</summary>
public static class CutPacker
{
    private const double Epsilon = 1e-6;

    /// <summary>Side of the square to cut for a finished patch, seam allowance included.</summary>
    /// <remarks>Slicing a square corner to corner puts seam allowance on the long edge too, hence the 2 + √2.</remarks>
    public static double CutSide(double finished, double seam, bool triangle) =>
        finished + seam * (triangle ? 2 + Math.Sqrt(2) : 2);

    /// <summary>Returns null when the squares do not all fit.</summary>
    public static FabricCuts? Pack(Fabric fabric, IReadOnlyList<(double Side, int Count, bool Slice)> demand)
    {
        var items = demand.Where(d => d.Count > 0).OrderByDescending(d => d.Side).ToArray();
        var area = items.Sum(d => d.Side * d.Side * d.Count);
        if (area > fabric.Area + Epsilon)
        {
            return null;
        }

        var placements = TryStrips(fabric.Width, fabric.Height, items);
        var rotated = placements is null;
        placements ??= TryStrips(fabric.Height, fabric.Width, items);
        return placements is null ? null : new FabricCuts(fabric.Id, rotated, placements, area / fabric.Area);
    }

    private static CutPlacement[]? TryStrips(double width, double height, (double Side, int Count, bool Slice)[] items)
    {
        var strips = new List<(double Y, double Height, double UsedWidth)>();
        var placed = new List<CutPlacement>();
        double bottom = 0;
        foreach (var (side, count, slice) in items)
        {
            for (var i = 0; i < count; i++)
            {
                var index = strips.FindIndex(s => s.Height + Epsilon >= side && s.UsedWidth + side <= width + Epsilon);
                if (index < 0)
                {
                    if (side > width + Epsilon || bottom + side > height + Epsilon)
                    {
                        return null;
                    }
                    strips.Add((bottom, side, 0));
                    bottom += side;
                    index = strips.Count - 1;
                }
                var strip = strips[index];
                placed.Add(new CutPlacement(strip.UsedWidth, strip.Y, side, slice));
                strips[index] = strip with { UsedWidth = strip.UsedWidth + side };
            }
        }
        return [.. placed];
    }
}
