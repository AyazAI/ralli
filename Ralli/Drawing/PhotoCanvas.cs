using Ralli.Core;
using SkiaSharp;
using Uno.WinUI.Graphics2DSK;
using Windows.Foundation;

namespace Ralli.Drawing;

public enum PieceUse { Scrap, Paper, LeftOut }

/// <summary>The photo with an outline around every piece that was found.</summary>
public sealed class PhotoCanvas : SKCanvasElement
{
    private SKImage? _photo;
    private IReadOnlyList<(FoundPiece Piece, PieceUse Use)> _pieces = [];
    private double _shrink = 1;
    private int _selected = -1;

    public void Show(SKImage? photo, double shrink, IReadOnlyList<(FoundPiece, PieceUse)> pieces, int selected)
    {
        (_photo, _shrink, _pieces, _selected) = (photo, shrink, pieces, selected);
        Invalidate();
    }

    public int PieceAt(Point point)
    {
        var (scale, x, y) = Frame(new Size(ActualWidth, ActualHeight));
        var index = -1;
        for (var i = 0; i < _pieces.Count; i++)
        {
            if (_pieces[i].Piece.Contains((point.X - x) / scale, (point.Y - y) / scale))
            {
                index = i;
            }
        }
        return index;
    }

    public Point CenterOf(FoundPiece piece)
    {
        var (scale, x, y) = Frame(new Size(ActualWidth, ActualHeight));
        return new Point(x + piece.CenterX * scale, y + piece.CenterY * scale);
    }

    /// <summary>Screen pixels per search pixel, and where the photo starts.</summary>
    private (double Scale, double X, double Y) Frame(Size area)
    {
        if (_photo is null)
        {
            return (1, 0, 0);
        }
        var scale = Math.Min(area.Width / _photo.Width, area.Height / _photo.Height);
        return (scale * _shrink, (area.Width - _photo.Width * scale) / 2, (area.Height - _photo.Height * scale) / 2);
    }

    protected override void RenderOverride(SKCanvas canvas, Size area)
    {
        if (_photo is null || area.Width < 8 || area.Height < 8)
        {
            return;
        }
        var (scale, x, y) = Frame(area);
        var width = (float)(_photo.Width * scale / _shrink);
        var height = (float)(_photo.Height * scale / _shrink);
        canvas.DrawImage(_photo, SKRect.Create((float)x, (float)y, width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

        for (var i = 0; i < _pieces.Count; i++)
        {
            var (piece, use) = _pieces[i];
            SKPoint Corner(double sx, double sy)
            {
                var (px, py) = piece.ToPhoto(sx * piece.Width / 2, sy * piece.Height / 2);
                return new((float)(x + px * scale), (float)(y + py * scale));
            }
            using var builder = new SKPathBuilder();
            builder.AddPoly([Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1)], close: true);
            using var path = builder.Detach();

            using var veil = new SKPaint { Color = new SKColor(0x15, 0x19, 0x3B, 150), IsAntialias = true };
            if (use == PieceUse.LeftOut)
            {
                canvas.DrawPath(path, veil);
            }
            var bold = i == _selected ? 3f : 0;
            using var dark = new SKPaint { Color = new SKColor(0x15, 0x19, 0x3B), IsStroke = true, StrokeWidth = 5 + bold, StrokeJoin = SKStrokeJoin.Round, IsAntialias = true };
            using var line = new SKPaint
            {
                Color = use == PieceUse.Paper ? new SKColor(0xF0, 0xA2, 0x02) : use == PieceUse.Scrap ? SKColors.White : new SKColor(0xA6, 0xAE, 0xCB),
                IsStroke = true, StrokeWidth = 2.5f + bold, StrokeJoin = SKStrokeJoin.Round, IsAntialias = true,
                PathEffect = use == PieceUse.LeftOut ? null : SKPathEffect.CreateDash([9, 5], 0),
            };
            canvas.DrawPath(path, dark);
            canvas.DrawPath(path, line);
        }
    }
}
