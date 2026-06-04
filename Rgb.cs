namespace Silk;

public readonly record struct Rgb(byte R, byte G, byte B);

public static class RgbExtensions
{
    public static Rgb LerpRgb(Rgb a, Rgb b, double distance)
    {
        double d = Math.Clamp(distance, 0.0, 1.0);
        return new Rgb(
            (byte)(a.R + d * (b.R - a.R)),
            (byte)(a.G + d * (b.G - a.G)),
            (byte)(a.B + d * (b.B - a.B)));
    }

    public static void FillGradient(Span<Rgb> image, int width, int height, Rgb topLeft, Rgb topRight, Rgb bottomLeft, Rgb bottomRight)
    {
        for (var y = 0; y < height; y++)
        {
            var dy = y / (height - 1.0);
            var left = LerpRgb(topLeft, bottomLeft, dy);
            var right = LerpRgb(topRight, bottomRight, dy);
            for (var x = 0; x < width; x++)
            {
                image[x + y * width] = LerpRgb(left, right, (double)(x / (width - 1.0)));
            }
        }
    }
}
