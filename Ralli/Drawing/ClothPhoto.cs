using Ralli.Core;
using SkiaSharp;

namespace Ralli.Drawing;

/// <summary>Turns a photo into something to search, and into small samples of the real cloth.</summary>
public static class ClothPhoto
{
    private const int LongestSide = 1500, SearchSide = 480, SamplePixels = 176;

    public static SKBitmap? Load(byte[] file)
    {
        using var data = SKData.CreateCopy(file);
        using var codec = SKCodec.Create(data);
        if (codec is null || SKBitmap.Decode(codec) is not { } raw)
        {
            return null;
        }
        using (raw)
        {
            var origin = codec.EncodedOrigin;
            var sideways = origin is SKEncodedOrigin.RightTop or SKEncodedOrigin.LeftBottom or SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightBottom;
            var scale = Math.Min(1f, (float)LongestSide / Math.Max(raw.Width, raw.Height));
            int width = (int)(raw.Width * scale), height = (int)(raw.Height * scale);
            var upright = new SKBitmap(sideways ? height : width, sideways ? width : height, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using var canvas = new SKCanvas(upright);
            using var image = SKImage.FromBitmap(raw);
            // Phones save photos as the sensor saw them, with a note on which way is up.
            canvas.Translate(upright.Width / 2f, upright.Height / 2f);
            canvas.RotateDegrees(origin switch
            {
                SKEncodedOrigin.BottomRight => 180,
                SKEncodedOrigin.RightTop => 90,
                SKEncodedOrigin.LeftBottom => 270,
                _ => 0,
            });
            canvas.DrawImage(image, SKRect.Create(-width / 2f, -height / 2f, width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            return upright;
        }
    }

    /// <summary>A small copy to search, and how many photo pixels one of its pixels covers.</summary>
    public static (Picture Picture, double Shrink) ForSearch(SKBitmap photo)
    {
        var shrink = Math.Max(1, Math.Max(photo.Width, photo.Height) / (double)SearchSide);
        using var small = new SKBitmap((int)(photo.Width / shrink), (int)(photo.Height / shrink), SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(small))
        using (var image = SKImage.FromBitmap(photo))
        {
            canvas.DrawImage(image, new SKRect(0, 0, small.Width, small.Height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
        var pixels = Array.ConvertAll(small.Pixels, c => (uint)(c.Red << 16 | c.Green << 8 | c.Blue));
        return (new Picture(small.Width, small.Height, pixels), shrink);
    }

    /// <summary>Cuts a straight square out of the middle of a piece. Returns a base64 JPEG and the width it shows, in photo pixels.</summary>
    public static (string Jpeg, double Side) Sample(SKBitmap photo, FoundPiece piece, double shrink)
    {
        var side = Math.Min(piece.Width, piece.Height) * 0.94 * shrink;
        using var sample = new SKBitmap(SamplePixels, SamplePixels, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(sample))
        using (var image = SKImage.FromBitmap(photo))
        {
            canvas.Translate(SamplePixels / 2f, SamplePixels / 2f);
            canvas.Scale((float)(SamplePixels / side));
            canvas.RotateRadians((float)-piece.Angle);
            canvas.Translate((float)(-piece.CenterX * shrink), (float)(-piece.CenterY * shrink));
            canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
        using var encoded = sample.Encode(SKEncodedImageFormat.Jpeg, 82);
        return (Convert.ToBase64String(encoded.ToArray()), side);
    }
}
