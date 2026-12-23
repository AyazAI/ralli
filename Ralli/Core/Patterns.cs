namespace Ralli.Core;

public static class Patterns
{
    private const PieceShape Sq = PieceShape.Square, TL = PieceShape.TriTopLeft, TR = PieceShape.TriTopRight,
        BL = PieceShape.TriBottomLeft, BR = PieceShape.TriBottomRight;

    /// <summary>Role tones run from 0 (dark) to 1 (light) and tell the planner which patches should stand out.</summary>
    public static IReadOnlyList<Pattern> All { get; } =
    [
        new("chequer", "Chequer", "Nine squares. The easiest place to start.", 3, [0.35, 0.85],
            Cells(3, (x, y) => (x + y) % 2 == 0 ? 0 : 1)),

        new("pinwheel", "Pinwheel", "Four blades that spin across the quilt.", 2, [0.35, 0.9],
        [
            .. Half(0, 0, BL, 0, 1), .. Half(1, 0, TL, 0, 1), .. Half(1, 1, TR, 0, 1), .. Half(0, 1, BR, 0, 1),
        ]),

        new("star", "Eight-point star", "A bright star on a quiet ground.", 4, [0.3, 0.9, 0.6],
        [
            new(0, 0, 1, Sq, 1), new(3, 0, 1, Sq, 1), new(0, 3, 1, Sq, 1), new(3, 3, 1, Sq, 1),
            new(1, 1, 2, Sq, 2),
            .. Half(1, 0, BL, 0, 1), .. Half(2, 0, BR, 0, 1),
            .. Half(1, 3, TL, 0, 1), .. Half(2, 3, TR, 0, 1),
            .. Half(0, 1, TR, 0, 1), .. Half(0, 2, BR, 0, 1),
            .. Half(3, 1, TL, 0, 1), .. Half(3, 2, BL, 0, 1),
        ]),

        new("steps", "Stepped diamond", "Small squares climb to the middle, like a ralli border.", 5, [0.25, 0.9, 0.6],
            Cells(5, (x, y) => (Math.Abs(x - 2) + Math.Abs(y - 2)) switch { 0 or 1 => 0, 2 => 2, _ => 1 })),

        new("arrows", "Flying arrows", "Rows of points that lead the eye upwards.", 4, [0.3, 0.9, 0.55],
        [
            .. Enumerable.Range(0, 2).SelectMany(row => Enumerable.Range(0, 2).SelectMany(col =>
            {
                var role = (row + col) % 2 == 0 ? 0 : 2;
                int x = col * 2, y = row * 2;
                return new Patch[][]
                {
                    Half(x, y, BR, role, 1), Half(x + 1, y, BL, role, 1),
                    [new(x, y + 1, 1, Sq, role), new(x + 1, y + 1, 1, Sq, role)],
                }.SelectMany(p => p);
            })),
        ]),
    ];

    public static Pattern Get(string id) => All.FirstOrDefault(p => p.Id == id) ?? All[0];

    private static Patch[] Cells(int grid, Func<int, int, int> role) =>
        [.. from y in Enumerable.Range(0, grid) from x in Enumerable.Range(0, grid) select new Patch(x, y, 1, Sq, role(x, y))];

    private static Patch[] Half(int x, int y, PieceShape shape, int role, int otherRole) =>
        [new(x, y, 1, shape, role), new(x, y, 1, Opposite(shape), otherRole)];

    private static PieceShape Opposite(PieceShape shape) => shape switch { TL => BR, BR => TL, TR => BL, _ => TR };
}
