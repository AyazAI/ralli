namespace Ralli.Core;

public static class Palette
{
    public static IReadOnlyList<(uint Rgb, string Name)> Colors { get; } =
    [
        (0xC4122F, "Red"), (0xF26A1B, "Orange"), (0xF0A202, "Mustard"), (0xF7DC5A, "Yellow"), (0x0B7A4B, "Green"), (0x8CBF3F, "Lime"),
        (0x1B2A6B, "Indigo"), (0x2D5FA8, "Blue"), (0x4FB3D9, "Sky"), (0x5B2A86, "Purple"), (0xE8447A, "Pink"), (0xF3B6C6, "Rose"),
        (0x6B3F24, "Brown"), (0xC9A27A, "Tan"), (0x1A1A1F, "Black"), (0x7C8293, "Grey"), (0xF6F3EA, "Cream"), (0xFFFFFF, "White"),
    ];

    public static string Nearest(uint rgb)
    {
        var color = OkLab.FromRgb(rgb);
        return Colors.MinBy(c => OkLab.FromRgb(c.Rgb).Distance(color)).Name;
    }
}
