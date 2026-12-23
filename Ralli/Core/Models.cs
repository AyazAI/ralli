namespace Ralli.Core;

public enum Print { Solid, Dots, Stripes, Checks, Stars, Leaves }

/// <summary>A piece of cloth the maker already owns. Sizes are the usable rectangle, in centimetres.</summary>
/// <remarks>Photo is a small JPEG of the real cloth, base64, showing PhotoCm of its width.</remarks>
public sealed record Fabric(string Id, string Name, uint Color, uint Accent, Print Print, double Width, double Height,
    string? Photo = null, double PhotoCm = 0)
{
    public double Area => Width * Height;
}

public enum PieceShape { Square, TriTopLeft, TriTopRight, TriBottomLeft, TriBottomRight }

/// <summary>A patch inside a block. X, Y and Size are in grid cells; triangles are named by their right-angle corner.</summary>
public sealed record Patch(int X, int Y, int Size, PieceShape Shape, int Role)
{
    public bool IsTriangle => Shape != PieceShape.Square;
}

public sealed record Pattern(string Id, string Name, string Note, int Grid, double[] RoleTone, Patch[] Patches)
{
    public int Roles => RoleTone.Length;
}

public sealed record QuiltSpec(string PatternId, int Columns, int Rows, double BlockCm, double SeamCm)
{
    public double WidthCm => Columns * BlockCm;
    public double HeightCm => Rows * BlockCm;
}

/// <summary>One square to cut from a fabric. A triangle pair is cut as a square, then sliced corner to corner.</summary>
public readonly record struct CutPlacement(double X, double Y, double Side, bool SliceDiagonally);

public sealed record FabricCuts(string FabricId, bool Rotated, CutPlacement[] Placements, double UsedFraction);

public sealed class Project
{
    public List<Fabric> Fabrics { get; set; } = [];
    public QuiltSpec Spec { get; set; } = new("pinwheel", 4, 5, 24, 0.75);
    /// <summary>Fabric id per patch, indexed block by block. Null means no scrap could supply it.</summary>
    public string?[] Assignment { get; set; } = [];
    public List<string> DoneSteps { get; set; } = [];
    public bool Inches { get; set; }
}
