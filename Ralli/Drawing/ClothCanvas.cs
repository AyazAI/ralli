using Ralli.Core;
using SkiaSharp;
using Uno.WinUI.Graphics2DSK;
using Windows.Foundation;

namespace Ralli.Drawing;

/// <summary>One scrap to scale, with the squares to cut from it when there are any.</summary>
public sealed class ClothCanvas : SKCanvasElement
{
    private Fabric? _fabric;
    private FabricCuts? _cuts;
    private double _longestCm;

    /// <summary>Fill the whole element with cloth instead of drawing the scrap to scale.</summary>
    public bool Swatch { get; set; }

    public void Show(Fabric fabric, FabricCuts? cuts = null, double longestCm = 0)
    {
        (_fabric, _cuts, _longestCm) = (fabric, cuts, longestCm);
        Invalidate();
    }

    protected override void RenderOverride(SKCanvas canvas, Size area)
    {
        if (_fabric is not { } fabric || area.Width < 4 || area.Height < 4)
        {
            return;
        }
        if (Swatch)
        {
            using var all = FabricPainter.PatchPath(PieceShape.Square, new SKRect(0, 0, (float)area.Width, (float)area.Height));
            FabricPainter.Fill(canvas, all, fabric, 6);
            return;
        }

        var (width, height) = _cuts is { Rotated: true } ? (fabric.Height, fabric.Width) : (fabric.Width, fabric.Height);
        var scale = (float)Math.Min((area.Width - 4) / Math.Max(width, _longestCm), (area.Height - 4) / height);
        var cloth = SKRect.Create(2, 2, (float)width * scale, (float)height * scale);
        using var path = FabricPainter.PatchPath(PieceShape.Square, cloth);
        FabricPainter.Fill(canvas, path, fabric, scale);

        using var veil = new SKPaint { Color = new SKColor(255, 255, 255, 150) };
        using var edge = new SKPaint { Color = new SKColor(0x15, 0x19, 0x3B), IsStroke = true, StrokeWidth = 1.5f, IsAntialias = true };
        if (_cuts is null)
        {
            canvas.DrawRect(cloth, edge);
            return;
        }

        canvas.DrawRect(cloth, veil);
        edge.PathEffect = SKPathEffect.CreateDash([5, 3], 0);
        foreach (var cut in _cuts.Placements)
        {
            var rect = SKRect.Create(2 + (float)cut.X * scale, 2 + (float)cut.Y * scale, (float)cut.Side * scale, (float)cut.Side * scale);
            using var piece = FabricPainter.PatchPath(PieceShape.Square, rect);
            FabricPainter.Fill(canvas, piece, fabric, scale);
            using var halo = new SKPaint { Color = SKColors.White, IsStroke = true, StrokeWidth = 3, IsAntialias = true };
            canvas.DrawPath(piece, halo);
            canvas.DrawPath(piece, edge);
            if (cut.SliceDiagonally)
            {
                canvas.DrawLine(rect.Left, rect.Bottom, rect.Right, rect.Top, halo);
                canvas.DrawLine(rect.Left, rect.Bottom, rect.Right, rect.Top, edge);
            }
        }
        edge.PathEffect = null;
        canvas.DrawRect(cloth, edge);
    }
}
