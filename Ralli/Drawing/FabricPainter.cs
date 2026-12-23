using Ralli.Core;
using SkiaSharp;

namespace Ralli.Drawing;

/// <summary>Draws cloth. Prints are sized in centimetres, so a dot is the same real size in every view.</summary>
public static class FabricPainter
{
    private static readonly Dictionary<string, SKImage?> Decoded = [];

    public static SKColor ToColor(uint rgb, byte alpha = 255) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, alpha);

    public static void Fill(SKCanvas canvas, SKPath shape, Fabric fabric, float pixelsPerCm)
    {
        if (Cloth(fabric) is { } cloth)
        {
            var bounds = shape.Bounds;
            var zoom = (float)fabric.PhotoCm * pixelsPerCm / cloth.Width;
            var place = SKMatrix.CreateScale(zoom, zoom).PostConcat(SKMatrix.CreateTranslation(bounds.Left, bounds.Top));
            // Mirroring hides the joins where the sample repeats.
            using var shader = cloth.ToShader(SKShaderTileMode.Mirror, SKShaderTileMode.Mirror, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), place);
            using var real = new SKPaint { Shader = shader, IsAntialias = true };
            canvas.DrawPath(shape, real);
            return;
        }

        using var ground = new SKPaint { Color = ToColor(fabric.Color), IsAntialias = true };
        canvas.DrawPath(shape, ground);
        if (fabric.Print == Print.Solid)
        {
            return;
        }

        canvas.Save();
        canvas.ClipPath(shape, antialias: true);
        using var ink = new SKPaint { Color = ToColor(fabric.Accent), IsAntialias = true };
        DrawPrint(canvas, shape.Bounds, fabric.Print, ink, pixelsPerCm);
        canvas.Restore();
    }

    /// <summary>The sample of real cloth, decoded once. Null when the scrap was described by hand.</summary>
    private static SKImage? Cloth(Fabric fabric)
    {
        if (fabric.Photo is not { } photo || fabric.PhotoCm <= 0)
        {
            return null;
        }
        if (!Decoded.TryGetValue(photo, out var image))
        {
            try
            {
                image = SKImage.FromEncodedData(Convert.FromBase64String(photo));
            }
            catch (FormatException)
            {
                image = null; // Fall back to the drawn colours.
            }
            Decoded[photo] = image;
        }
        return image;
    }

    public static SKPath PatchPath(PieceShape shape, SKRect r)
    {
        SKPoint tl = new(r.Left, r.Top), tr = new(r.Right, r.Top), bl = new(r.Left, r.Bottom), br = new(r.Right, r.Bottom);
        SKPoint[] points = shape switch
        {
            PieceShape.TriTopLeft => [tl, tr, bl],
            PieceShape.TriTopRight => [tl, tr, br],
            PieceShape.TriBottomLeft => [tl, br, bl],
            PieceShape.TriBottomRight => [tr, br, bl],
            _ => [tl, tr, br, bl],
        };
        using var builder = new SKPathBuilder();
        builder.AddPoly(points, close: true);
        return builder.Detach();
    }

    private static void DrawPrint(SKCanvas canvas, SKRect area, Print print, SKPaint ink, float cm)
    {
        var step = cm * (print switch { Print.Stripes => 1.1f, Print.Checks => 2.2f, Print.Dots => 1.7f, _ => 3.2f });
        if (step < 2.5f)
        {
            // Too small to resolve: tint instead of drawing noise.
            ink.Color = ink.Color.WithAlpha(70);
            canvas.DrawRect(area, ink);
            return;
        }

        if (print is Print.Stripes or Print.Checks)
        {
            if (print == Print.Checks)
            {
                ink.Color = ink.Color.WithAlpha(150);
            }
            for (var x = MathF.Floor(area.Left / step) * step; x < area.Right; x += step)
            {
                canvas.DrawRect(x, area.Top, step * (print == Print.Checks ? 0.5f : 0.4f), area.Height, ink);
            }
            for (var y = MathF.Floor(area.Top / step) * step; print == Print.Checks && y < area.Bottom; y += step)
            {
                canvas.DrawRect(area.Left, y, area.Width, step * 0.5f, ink);
            }
            return;
        }

        using var motif = Motif(print, step);
        for (var row = (int)MathF.Floor(area.Top / step) - 1; row * step < area.Bottom + step; row++)
        {
            var shift = (row & 1) == 0 ? 0 : step / 2;
            for (var x = (MathF.Floor(area.Left / step) - 1) * step + shift; x < area.Right + step; x += step)
            {
                canvas.Save();
                canvas.Translate(x, row * step);
                canvas.DrawPath(motif, ink);
                canvas.Restore();
            }
        }
    }

    private static SKPath Motif(Print print, float step)
    {
        using var builder = new SKPathBuilder();
        switch (print)
        {
            case Print.Dots:
                builder.AddCircle(0, 0, step * 0.2f);
                break;
            case Print.Stars:
                // An eight-point star, as on ajrak block prints.
                var points = Enumerable.Range(0, 16).Select(i =>
                {
                    var radius = step * (i % 2 == 0 ? 0.4f : 0.2f);
                    var angle = i * MathF.PI / 8;
                    return new SKPoint(radius * MathF.Cos(angle), radius * MathF.Sin(angle));
                }).ToArray();
                builder.AddPoly(points, close: true);
                break;
            default:
                var s = step * 0.42f;
                builder.MoveTo(-s, s * 0.6f);
                builder.QuadTo(-s * 0.7f, -s * 0.8f, s, -s * 0.6f);
                builder.QuadTo(s * 0.7f, s * 0.8f, -s, s * 0.6f);
                builder.Close();
                break;
        }
        return builder.Detach();
    }
}
