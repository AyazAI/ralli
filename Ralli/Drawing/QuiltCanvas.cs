using System.Diagnostics;
using Ralli.Core;
using SkiaSharp;
using Uno.WinUI.Graphics2DSK;
using Windows.Foundation;

namespace Ralli.Drawing;

/// <summary>The quilt itself. Patches that change cloth settle into place, so you can watch the planner think.</summary>
public sealed class QuiltCanvas : SKCanvasElement
{
    private const double SettleMs = 260;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private Dictionary<string, Fabric> _fabrics = [];
    private QuiltSpec? _spec;
    private string?[] _patches = [];
    private double[] _changedAt = [];
    private DispatcherTimer? _timer;
    private int _focusBlock = -1;

    /// <summary>Only this block is drawn at full strength, or -1 for all.</summary>
    public int FocusBlock
    {
        get => _focusBlock;
        set { _focusBlock = value; Invalidate(); }
    }

    /// <summary>Draws one block filling the canvas, for the sewing steps.</summary>
    public bool ZoomToFocus { get; set; }

    public bool ShowStitching { get; set; } = true;
    public int SelectedPatch { get; private set; } = -1;

    public QuiltCanvas()
    {
        Unloaded += (_, _) => _timer?.Stop();
    }

    public void Show(IEnumerable<Fabric> fabrics, QuiltSpec spec, string?[] patches, bool animate = true)
    {
        var now = _clock.Elapsed.TotalMilliseconds;
        var pattern = Patterns.Get(spec.PatternId);
        var sameLayout = _spec is { } old && old.PatternId == spec.PatternId && old.Columns == spec.Columns && old.Rows == spec.Rows
            && _patches.Length == patches.Length;
        var changedAt = new double[patches.Length];
        for (var i = 0; i < patches.Length; i++)
        {
            changedAt[i] = !animate ? double.MinValue
                : !sameLayout ? now + 18 * (i / pattern.Patches.Length)
                : _patches[i] != patches[i] ? now
                : _changedAt[i];
        }
        _fabrics = fabrics.ToDictionary(f => f.Id);
        (_spec, _patches, _changedAt) = (spec, patches, changedAt);
        Invalidate();

        if (animate)
        {
            _timer ??= CreateTimer();
            _timer.Start();
        }
    }

    public void Select(int patch)
    {
        SelectedPatch = patch;
        Invalidate();
    }

    private DispatcherTimer CreateTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += (_, _) =>
        {
            Invalidate();
            if (_changedAt.Length == 0 || _clock.Elapsed.TotalMilliseconds > _changedAt.Max() + SettleMs)
            {
                timer.Stop();
            }
        };
        return timer;
    }

    private (float Scale, float X, float Y) Frame(Size area, QuiltSpec spec)
    {
        double border = ZoomToFocus ? 0.6 : BorderCm(spec);
        double width = (ZoomToFocus ? spec.BlockCm : spec.WidthCm) + 2 * border, height = (ZoomToFocus ? spec.BlockCm : spec.HeightCm) + 2 * border;
        var scale = Math.Min(area.Width / width, area.Height / height);
        double x = (area.Width - width * scale) / 2 + border * scale, y = (area.Height - height * scale) / 2 + border * scale;
        if (ZoomToFocus && FocusBlock >= 0)
        {
            x -= FocusBlock % spec.Columns * spec.BlockCm * scale;
            y -= FocusBlock / spec.Columns * spec.BlockCm * scale;
        }
        return ((float)scale, (float)x, (float)y);
    }

    private static double BorderCm(QuiltSpec spec) => Math.Max(3, spec.WidthCm * 0.035);

    /// <summary>Index of the patch under a point in this element, or -1.</summary>
    public int PatchAt(Point point)
    {
        if (_spec is not { } spec || _patches.Length == 0)
        {
            return -1;
        }
        var pattern = Patterns.Get(spec.PatternId);
        var (scale, ox, oy) = Frame(new Size(ActualWidth, ActualHeight), spec);
        double x = (point.X - ox) / (scale * spec.BlockCm), y = (point.Y - oy) / (scale * spec.BlockCm);
        if (x < 0 || y < 0 || x >= spec.Columns || y >= spec.Rows)
        {
            return -1;
        }
        var block = (int)y * spec.Columns + (int)x;
        double gx = (x - (int)x) * pattern.Grid, gy = (y - (int)y) * pattern.Grid;
        var inBlock = Array.FindIndex(pattern.Patches, p =>
        {
            double u = (gx - p.X) / p.Size, v = (gy - p.Y) / p.Size;
            return u is >= 0 and <= 1 && v is >= 0 and <= 1 && p.Shape switch
            {
                PieceShape.TriTopLeft => u + v <= 1,
                PieceShape.TriBottomRight => u + v >= 1,
                PieceShape.TriTopRight => u >= v,
                PieceShape.TriBottomLeft => u <= v,
                _ => true,
            };
        });
        return inBlock < 0 ? -1 : block * pattern.Patches.Length + inBlock;
    }

    protected override void RenderOverride(SKCanvas canvas, Size area)
    {
        if (_spec is not { } spec || area.Width < 8 || area.Height < 8)
        {
            return;
        }
        var pattern = Patterns.Get(spec.PatternId);
        var (scale, ox, oy) = Frame(area, spec);
        float block = (float)spec.BlockCm * scale, cell = block / pattern.Grid;
        var now = _clock.Elapsed.TotalMilliseconds;

        if (!ZoomToFocus)
        {
            DrawBinding(canvas, new SKRect(ox, oy, ox + spec.Columns * block, oy + spec.Rows * block), (float)BorderCm(spec) * scale);
        }

        using var empty = new SKPaint { Color = new SKColor(0xDD, 0xE1, 0xEE), IsAntialias = true };
        using var emptyEdge = new SKPaint { Color = new SKColor(0xA6, 0xAE, 0xCB), IsStroke = true, StrokeWidth = 1, IsAntialias = true, PathEffect = SKPathEffect.CreateDash([3, 3], 0) };
        using var seam = new SKPaint { Color = new SKColor(0, 0, 0, 46), IsStroke = true, StrokeWidth = Math.Max(0.7f, 0.12f * scale), IsAntialias = true };
        using var veil = new SKPaint { Color = new SKColor(255, 255, 255, 185) };

        for (var i = 0; i < _patches.Length; i++)
        {
            var b = i / pattern.Patches.Length;
            if (ZoomToFocus && b != FocusBlock)
            {
                continue;
            }
            var patch = pattern.Patches[i % pattern.Patches.Length];
            var x = ox + b % spec.Columns * block + patch.X * cell;
            var y = oy + b / spec.Columns * block + patch.Y * cell;
            var rect = new SKRect(x, y, x + patch.Size * cell, y + patch.Size * cell);

            var t = Math.Clamp((now - _changedAt[i]) / SettleMs, 0, 1);
            if (t <= 0)
            {
                continue;
            }
            if (t < 1)
            {
                var eased = 1 - Math.Pow(1 - t, 3);
                rect.Inflate((float)((eased - 1) * 0.28 * rect.Width), (float)((eased - 1) * 0.28 * rect.Height));
            }

            using var path = FabricPainter.PatchPath(patch.Shape, rect);
            if (_patches[i] is { } id && _fabrics.TryGetValue(id, out var fabric))
            {
                FabricPainter.Fill(canvas, path, fabric, scale);
                canvas.DrawPath(path, seam);
            }
            else
            {
                canvas.DrawPath(path, empty);
                canvas.DrawPath(path, emptyEdge);
            }
        }

        if (ShowStitching && now > (_changedAt.Length == 0 ? 0 : _changedAt.Max()) + SettleMs)
        {
            DrawStitching(canvas, spec, pattern, ox, oy, block, scale);
        }

        if (FocusBlock >= 0 && !ZoomToFocus)
        {
            for (var b = 0; b < spec.Columns * spec.Rows; b++)
            {
                if (b != FocusBlock)
                {
                    canvas.DrawRect(ox + b % spec.Columns * block, oy + b / spec.Columns * block, block, block, veil);
                }
            }
        }
        DrawSelection(canvas, spec, pattern, ox, oy, block, cell);
    }

    private void DrawSelection(SKCanvas canvas, QuiltSpec spec, Pattern pattern, float ox, float oy, float block, float cell)
    {
        if (SelectedPatch < 0 || SelectedPatch >= _patches.Length)
        {
            return;
        }
        int b = SelectedPatch / pattern.Patches.Length, role = pattern.Patches[SelectedPatch % pattern.Patches.Length].Role;
        using var halo = new SKPaint { Color = SKColors.White, IsStroke = true, StrokeWidth = 5, StrokeJoin = SKStrokeJoin.Round, IsAntialias = true };
        using var line = new SKPaint { Color = new SKColor(0x15, 0x19, 0x3B), IsStroke = true, StrokeWidth = 2.5f, StrokeJoin = SKStrokeJoin.Round, IsAntialias = true };
        foreach (var paint in new[] { halo, line })
        {
            foreach (var patch in pattern.Patches.Where(p => p.Role == role))
            {
                var x = ox + b % spec.Columns * block + patch.X * cell;
                var y = oy + b / spec.Columns * block + patch.Y * cell;
                using var path = FabricPainter.PatchPath(patch.Shape, new SKRect(x, y, x + patch.Size * cell, y + patch.Size * cell));
                canvas.DrawPath(path, paint);
            }
        }
    }

    /// <summary>Rallis are held together by long parallel lines of running stitch across the whole cloth.</summary>
    private static void DrawStitching(SKCanvas canvas, QuiltSpec spec, Pattern pattern, float ox, float oy, float block, float scale)
    {
        var dash = 0.75f * scale;
        if (dash < 1.6f)
        {
            return;
        }
        using var thread = new SKPaint
        {
            Color = new SKColor(255, 255, 255, 120), IsStroke = true, IsAntialias = true,
            StrokeWidth = Math.Clamp(0.14f * scale, 0.7f, 2.2f), StrokeCap = SKStrokeCap.Round,
            PathEffect = SKPathEffect.CreateDash([dash, dash * 0.8f], 0),
        };
        var lines = pattern.Grid * 2;
        for (var i = 0; i < spec.Rows * lines; i++)
        {
            var y = oy + (i + 0.5f) * block / lines;
            canvas.DrawLine(ox, y, ox + spec.Columns * block, y, thread);
        }
    }

    /// <summary>The dark edging with a row of small points, after the stepped borders on Sindhi quilts.</summary>
    private static void DrawBinding(SKCanvas canvas, SKRect quilt, float border)
    {
        using var shadow = new SKPaint { Color = new SKColor(0x15, 0x19, 0x3B, 40), IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 9) };
        using var cloth = new SKPaint { Color = new SKColor(0x15, 0x19, 0x3B), IsAntialias = true };
        using var points = new SKPaint { Color = new SKColor(0xF0, 0xA2, 0x02), IsAntialias = true };
        var outer = quilt;
        outer.Inflate(border, border);
        var under = outer;
        under.Offset(0, 5);
        canvas.DrawRoundRect(under, 3, 3, shadow);
        canvas.DrawRoundRect(outer, 2, 2, cloth);

        DrawPoints(canvas, points, quilt.Left, quilt.Top, quilt.Width, border * 0.6f, 0);
        DrawPoints(canvas, points, quilt.Right, quilt.Bottom, quilt.Width, border * 0.6f, 180);
        DrawPoints(canvas, points, quilt.Right, quilt.Top, quilt.Height, border * 0.6f, 90);
        DrawPoints(canvas, points, quilt.Left, quilt.Bottom, quilt.Height, border * 0.6f, 270);
    }

    private static void DrawPoints(SKCanvas canvas, SKPaint paint, float x, float y, float length, float height, float degrees)
    {
        var count = Math.Max(1, (int)MathF.Round(length / (height * 1.8f)));
        var step = length / count;
        using var builder = new SKPathBuilder();
        for (var i = 0; i < count; i++)
        {
            builder.AddPoly([new(i * step, 0), new((i + 0.5f) * step, -height), new((i + 1) * step, 0)], close: true);
        }
        using var path = builder.Detach();
        canvas.Save();
        canvas.Translate(x, y);
        canvas.RotateDegrees(degrees);
        canvas.DrawPath(path, paint);
        canvas.Restore();
    }
}
