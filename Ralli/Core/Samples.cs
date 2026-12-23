namespace Ralli.Core;

public static class Samples
{
    /// <summary>A believable basket of leftovers, so the first launch has something to sew with.</summary>
    public static List<Fabric> Basket() =>
    [
        new("s1", "Red kameez", 0xC4122F, 0xFFFFFF, Print.Solid, 70, 48),
        new("s2", "Mustard dupatta", 0xF0A202, 0xC4122F, Print.Dots, 90, 40),
        new("s3", "Indigo ajrak", 0x1B2A6B, 0xF6F3EA, Print.Stars, 80, 55),
        new("s4", "White bedsheet", 0xF6F3EA, 0xE3DCC8, Print.Solid, 120, 90),
        new("s5", "Black shalwar", 0x1A1A1F, 0x3A3A44, Print.Solid, 60, 50),
        new("s6", "Green curtain", 0x0B7A4B, 0xF0A202, Print.Leaves, 75, 45),
        new("s7", "Pink frock", 0xE8447A, 0xFFFFFF, Print.Dots, 50, 40),
        new("s8", "Orange lining", 0xF26A1B, 0xFFFFFF, Print.Solid, 55, 42),
        new("s9", "Striped shirt", 0xCFE3F5, 0x2D5FA8, Print.Stripes, 60, 45),
        new("s10", "Checked tablecloth", 0xFFF4D6, 0xC4122F, Print.Checks, 70, 60),
        new("s11", "Purple blouse", 0x5B2A86, 0xF0A202, Print.Stars, 45, 40),
        new("s12", "Sky pillowcase", 0x4FB3D9, 0xFFFFFF, Print.Leaves, 48, 48),
    ];
}
