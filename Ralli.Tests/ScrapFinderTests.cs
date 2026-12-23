using Ralli.Core;

namespace Ralli.Tests;

public class ScrapFinderTests
{
    private const uint Table = 0x9A7B5C;

    /// <summary>Draws turned rectangles on a grainy table at a known scale.</summary>
    private static Picture Draw(double pixelsPerCm, params (double X, double Y, double W, double H, double Degrees, uint Color, uint? Dot)[] pieces)
    {
        int width = (int)(90 * pixelsPerCm), height = (int)(70 * pixelsPerCm);
        var random = new Random(3);
        var pixels = new uint[width * height];
        for (var i = 0; i < pixels.Length; i++)
        {
            double cx = i % width / pixelsPerCm, cy = i / width / pixelsPerCm;
            var color = Table;
            foreach (var p in pieces)
            {
                double angle = p.Degrees * Math.PI / 180, dx = cx - p.X, dy = cy - p.Y;
                double u = dx * Math.Cos(angle) + dy * Math.Sin(angle), v = -dx * Math.Sin(angle) + dy * Math.Cos(angle);
                if (Math.Abs(u) <= p.W / 2 && Math.Abs(v) <= p.H / 2)
                {
                    var onDot = Math.Pow(u / 3 - Math.Round(u / 3), 2) + Math.Pow(v / 3 - Math.Round(v / 3), 2) < 0.08;
                    color = p.Dot is { } dot && onDot ? dot : p.Color;
                }
            }
            var grain = random.Next(-9, 10);
            uint Shade(int shift) => (uint)Math.Clamp((int)(color >> shift & 0xFF) + grain, 0, 255) << shift;
            pixels[i] = Shade(16) | Shade(8) | Shade(0);
        }
        return new Picture(width, height, pixels);
    }

    [Test]
    public void Finds_each_piece_and_measures_it_against_the_paper()
    {
        var picture = Draw(5,
            (16, 18, 29.7, 21, 0, 0xFAFAF7, null),
            (55, 18, 30, 20, 12, 0xC4122F, null),
            (20, 50, 25, 25, 40, 0x1B2A6B, 0xF6F3EA),
            (62, 50, 40, 12, -20, 0x0B7A4B, null));

        var pieces = ScrapFinder.Find(picture);
        pieces.Should().HaveCount(4);

        var paper = ScrapFinder.GuessPaper(pieces)!;
        paper.Contains(16 * 5, 18 * 5).Should().BeTrue();
        var scale = Reference.All[0].CmPerPixel(paper);
        foreach (var (x, y, w, h) in new[] { (55, 18, 30, 20), (20, 50, 25, 25), (62, 50, 40, 12) })
        {
            var piece = pieces.Single(p => p.Contains(x * 5, y * 5));
            (Math.Max(piece.Width, piece.Height) * scale).Should().BeApproximately(Math.Max(w, h), Math.Max(w, h) * 0.05);
            (Math.Min(piece.Width, piece.Height) * scale).Should().BeApproximately(Math.Min(w, h), Math.Max(w, h) * 0.05);
        }
    }

    [Test]
    public void Names_the_main_colour_and_the_print()
    {
        var piece = ScrapFinder.Find(Draw(5, (45, 35, 40, 30, 0, 0x1B2A6B, 0xF6F3EA))).Single();
        Palette.Nearest(piece.Color).Should().Be("Indigo");
        piece.TwoTone.Should().BeTrue();
        Palette.Nearest(piece.Accent).Should().BeOneOf("Cream", "White");
    }

    [Test]
    public void No_paper_is_guessed_when_there_is_none() =>
        ScrapFinder.GuessPaper(ScrapFinder.Find(Draw(5, (45, 35, 40, 30, 0, 0xC4122F, null)))).Should().BeNull();

    [Test]
    public void An_empty_table_has_no_scraps() => ScrapFinder.Find(Draw(5)).Should().BeEmpty();

    [TestCase(20.49, 20)]
    [TestCase(20.5, 20.5)]
    public void Sizes_never_round_up(double cm, double expected) => ScrapFinder.UsableCm(cm).Should().Be(expected);
}
