namespace Ralli.Core;

/// <summary>A photo as plain 0xRRGGBB pixels, so finding scraps needs no graphics library.</summary>
public sealed record Picture(int Width, int Height, uint[] Pixels);

/// <summary>
/// The largest rectangle that fits inside one piece of cloth in the photo, in photo pixels.
/// Angle turns the rectangle's own x axis, in radians.
/// </summary>
public sealed record FoundPiece(double CenterX, double CenterY, double Angle, double Width, double Height, double Filled, uint Color, uint Accent, bool TwoTone)
{
    public (double X, double Y) ToPhoto(double x, double y) =>
        (CenterX + x * Math.Cos(Angle) - y * Math.Sin(Angle), CenterY + x * Math.Sin(Angle) + y * Math.Cos(Angle));

    public bool Contains(double x, double y)
    {
        double dx = x - CenterX, dy = y - CenterY;
        return Math.Abs(dx * Math.Cos(Angle) + dy * Math.Sin(Angle)) <= Width / 2
            && Math.Abs(-dx * Math.Sin(Angle) + dy * Math.Cos(Angle)) <= Height / 2;
    }
}

/// <summary>Something of known size lying next to the cloth. It turns pixels into centimetres.</summary>
public sealed record Reference(string Name, double LongCm, double ShortCm)
{
    public static IReadOnlyList<Reference> All { get; } =
        [new("A4 paper", 29.7, 21.0), new("US Letter paper", 27.94, 21.59), new("Bank card", 8.56, 5.398)];

    public double CmPerPixel(FoundPiece piece) => Math.Sqrt(LongCm * ShortCm / (piece.Width * piece.Height));
}

/// <summary>
/// Finds separate pieces of cloth on a plain surface, photographed from above. Runs on the device: no photo is uploaded.
/// </summary>
public static class ScrapFinder
{
    private const int SearchCells = 110;

    public static List<FoundPiece> Find(Picture picture)
    {
        var lab = Array.ConvertAll(picture.Pixels, OkLab.FromRgb);
        var mask = Smooth(Foreground(picture, lab), picture.Width, picture.Height);
        var smallest = picture.Pixels.Length * 0.004;
        return [.. Components(mask, picture.Width, picture.Height)
            .Where(c => c.Count >= smallest)
            .Select(c => Measure(c, picture, lab))
            .Where(p => Math.Min(p.Width, p.Height) >= 6)
            .OrderBy(p => p.CenterY + 0.2 * p.CenterX)];
    }

    /// <summary>The piece most like a sheet of paper: pale, colourless, plain and the right shape. Null when nothing fits.</summary>
    public static FoundPiece? GuessPaper(IEnumerable<FoundPiece> pieces) =>
        pieces.Where(p =>
        {
            var color = OkLab.FromRgb(p.Color);
            var shape = Math.Max(p.Width, p.Height) / Math.Min(p.Width, p.Height);
            return color.L > 0.82 && Math.Sqrt(color.A * color.A + color.B * color.B) < 0.045 && !p.TwoTone
                && p.Filled > 0.88 && shape is > 1.2 and < 1.52;
        }).MaxBy(p => p.Filled + OkLab.FromRgb(p.Color).L);

    /// <summary>Sizes are rounded down to half a centimetre, so a plan never counts on cloth that isn't there.</summary>
    public static double UsableCm(double cm) => Math.Max(1, Math.Floor(cm * 2) / 2);

    private static bool[] Foreground(Picture picture, OkLab[] lab)
    {
        // The edge of the photo is assumed to be table.
        int w = picture.Width, h = picture.Height, rim = Math.Max(2, Math.Min(w, h) / 50);
        var edge = new List<OkLab>();
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                if (x < rim || y < rim || x >= w - rim || y >= h - rim)
                {
                    edge.Add(lab[y * w + x]);
                }
            }
        }
        var table = new OkLab(Median(edge.Select(c => c.L)), Median(edge.Select(c => c.A)), Median(edge.Select(c => c.B)));
        var typical = Median(edge.Select(c => c.Distance(table)));
        var threshold = Math.Clamp(typical * 3.5, 0.07, 0.17);
        return Array.ConvertAll(lab, c => c.Distance(table) > threshold);
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return sorted[sorted.Length / 2];
    }

    /// <summary>Majority vote over a small window: closes pinholes in prints and drops specks of table grain.</summary>
    private static bool[] Smooth(bool[] mask, int w, int h)
    {
        var radius = Math.Max(1, Math.Min(w, h) / 160);
        var sums = new int[(w + 1) * (h + 1)];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                sums[(y + 1) * (w + 1) + x + 1] = (mask[y * w + x] ? 1 : 0)
                    + sums[y * (w + 1) + x + 1] + sums[(y + 1) * (w + 1) + x] - sums[y * (w + 1) + x];
            }
        }
        var result = new bool[mask.Length];
        for (var y = 0; y < h; y++)
        {
            int top = Math.Max(0, y - radius), bottom = Math.Min(h, y + radius + 1);
            for (var x = 0; x < w; x++)
            {
                int left = Math.Max(0, x - radius), right = Math.Min(w, x + radius + 1);
                var count = sums[bottom * (w + 1) + right] - sums[top * (w + 1) + right] - sums[bottom * (w + 1) + left] + sums[top * (w + 1) + left];
                result[y * w + x] = count * 2 > (bottom - top) * (right - left);
            }
        }
        return result;
    }

    private static List<List<int>> Components(bool[] mask, int w, int h)
    {
        var seen = new bool[mask.Length];
        var found = new List<List<int>>();
        var queue = new Queue<int>();
        for (var start = 0; start < mask.Length; start++)
        {
            if (!mask[start] || seen[start])
            {
                continue;
            }
            var component = new List<int>();
            seen[start] = true;
            queue.Enqueue(start);
            while (queue.TryDequeue(out var i))
            {
                component.Add(i);
                int x = i % w, y = i / w;
                Visit(x > 0, i - 1);
                Visit(x < w - 1, i + 1);
                Visit(y > 0, i - w);
                Visit(y < h - 1, i + w);
            }
            found.Add(component);
        }
        return found;

        void Visit(bool inside, int i)
        {
            if (inside && mask[i] && !seen[i])
            {
                seen[i] = true;
                queue.Enqueue(i);
            }
        }
    }

    private static FoundPiece Measure(List<int> component, Picture picture, OkLab[] lab)
    {
        var w = picture.Width;
        int left = component.Min(i => i % w), right = component.Max(i => i % w), top = component.Min(i => i / w), bottom = component.Max(i => i / w);
        int bw = right - left + 1, bh = bottom - top + 1;
        var inside = new bool[bw * bh];
        foreach (var i in component)
        {
            inside[(i / w - top) * bw + i % w - left] = true;
        }
        FillHoles(inside, bw, bh);

        var best = default(Rect);
        for (var degrees = 0; degrees < 90; degrees += 5)
        {
            Keep(degrees);
        }
        var coarse = best.Angle * 180 / Math.PI;
        for (var offset = -4; offset <= 4; offset++)
        {
            Keep(coarse + offset);
        }

        var (color, accent, twoTone) = Colors(best, picture, lab, left, top);
        return new FoundPiece(best.X + left, best.Y + top, best.Angle, best.Width, best.Height,
            best.Width * best.Height / component.Count, color, accent, twoTone);

        void Keep(double degrees)
        {
            var rect = LargestRectangle(inside, bw, bh, degrees * Math.PI / 180);
            if (rect.Width * rect.Height > best.Width * best.Height)
            {
                best = rect;
            }
        }
    }

    private readonly record struct Rect(double X, double Y, double Angle, double Width, double Height);

    /// <summary>Holes are pale motifs that match the table, not gaps in the cloth.</summary>
    private static void FillHoles(bool[] inside, int w, int h)
    {
        var outside = new bool[inside.Length];
        var queue = new Queue<int>();
        for (var x = 0; x < w; x++) { Add(x); Add((h - 1) * w + x); }
        for (var y = 0; y < h; y++) { Add(y * w); Add(y * w + w - 1); }
        while (queue.TryDequeue(out var i))
        {
            int x = i % w, y = i / w;
            if (x > 0) Add(i - 1);
            if (x < w - 1) Add(i + 1);
            if (y > 0) Add(i - w);
            if (y < h - 1) Add(i + w);
        }
        for (var i = 0; i < inside.Length; i++)
        {
            inside[i] = !outside[i];
        }

        void Add(int i)
        {
            if (!inside[i] && !outside[i])
            {
                outside[i] = true;
                queue.Enqueue(i);
            }
        }
    }

    /// <summary>Largest rectangle at one angle: sample the piece on a turned grid, then scan it row by row as a histogram.</summary>
    private static Rect LargestRectangle(bool[] inside, int w, int h, double angle)
    {
        double cos = Math.Cos(angle), sin = Math.Sin(angle);
        double spanX = w * Math.Abs(cos) + h * Math.Abs(sin), spanY = w * Math.Abs(sin) + h * Math.Abs(cos);
        var cell = Math.Max(0.5, Math.Max(spanX, spanY) / SearchCells);
        int columns = (int)Math.Ceiling(spanX / cell), rows = (int)Math.Ceiling(spanY / cell);
        var heights = new int[columns + 1];
        var stack = new Stack<int>();
        int bestArea = 0, bestLeft = 0, bestTop = 0, bestWidth = 0, bestHeight = 0;
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                double u = (column + 0.5) * cell - spanX / 2, v = (row + 0.5) * cell - spanY / 2;
                int x = (int)Math.Floor(w / 2.0 + u * cos - v * sin), y = (int)Math.Floor(h / 2.0 + u * sin + v * cos);
                heights[column] = x >= 0 && y >= 0 && x < w && y < h && inside[y * w + x] ? heights[column] + 1 : 0;
            }
            stack.Clear();
            for (var column = 0; column <= columns; column++)
            {
                while (stack.Count > 0 && heights[stack.Peek()] >= heights[column])
                {
                    var height = heights[stack.Pop()];
                    var start = stack.Count > 0 ? stack.Peek() + 1 : 0;
                    if (height * (column - start) > bestArea)
                    {
                        bestArea = height * (column - start);
                        (bestLeft, bestTop, bestWidth, bestHeight) = (start, row - height + 1, column - start, height);
                    }
                }
                stack.Push(column);
            }
        }
        double cu = (bestLeft + bestWidth / 2.0) * cell - spanX / 2, cv = (bestTop + bestHeight / 2.0) * cell - spanY / 2;
        return new Rect(w / 2.0 + cu * cos - cv * sin, h / 2.0 + cu * sin + cv * cos, angle, bestWidth * cell, bestHeight * cell);
    }

    /// <summary>Splits the cloth's pixels into two colours; the larger group is the main one.</summary>
    private static (uint Main, uint Accent, bool TwoTone) Colors(Rect rect, Picture picture, OkLab[] lab, int left, int top)
    {
        var samples = new List<int>();
        for (var v = -0.45; v <= 0.45; v += 0.025)
        {
            for (var u = -0.45; u <= 0.45; u += 0.025)
            {
                double x = u * rect.Width, y = v * rect.Height;
                var px = (int)(left + rect.X + x * Math.Cos(rect.Angle) - y * Math.Sin(rect.Angle));
                var py = (int)(top + rect.Y + x * Math.Sin(rect.Angle) + y * Math.Cos(rect.Angle));
                samples.Add(Math.Clamp(py, 0, picture.Height - 1) * picture.Width + Math.Clamp(px, 0, picture.Width - 1));
            }
        }
        var first = lab[samples[0]];
        var a = lab[samples.MaxBy(i => lab[i].Distance(first))];
        var b = lab[samples.MaxBy(i => lab[i].Distance(a))];
        List<int> inA = [], inB = [];
        for (var pass = 0; pass < 8; pass++)
        {
            inA = [.. samples.Where(i => lab[i].Distance(a) <= lab[i].Distance(b))];
            inB = [.. samples.Except(inA)];
            if (inB.Count == 0)
            {
                break;
            }
            a = Mean(inA);
            b = Mean(inB);
        }
        if (inB.Count > inA.Count)
        {
            (inA, inB, a, b) = (inB, inA, b, a);
        }
        var twoTone = inB.Count > samples.Count * 0.08 && a.Distance(b) > 0.14;
        return (Rgb(twoTone ? inA : samples), Rgb(twoTone ? inB : samples), twoTone);

        OkLab Mean(List<int> group) => new(group.Average(i => lab[i].L), group.Average(i => lab[i].A), group.Average(i => lab[i].B));

        uint Rgb(List<int> group)
        {
            uint Channel(int shift) => (uint)Math.Round(group.Average(i => (double)(picture.Pixels[i] >> shift & 0xFF)));
            return Channel(16) << 16 | Channel(8) << 8 | Channel(0);
        }
    }
}
