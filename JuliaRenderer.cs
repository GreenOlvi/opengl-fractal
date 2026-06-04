using System.Numerics;

namespace Silk;

public sealed class JuliaRenderer(int MaxIterations, double EscapeRadius, Func<double, uint> ColorFunction)
{
    private readonly double _escapeRadius2 = EscapeRadius * EscapeRadius;

    public void Render(PixelBuffer buffer, double xMin, double xMax, double yMin, double yMax, Complex c)
    {
        Parallel.For(0, buffer.Height, row =>
        {
            var y = yMin + (yMax - yMin) * row / buffer.Height;
            for (var col = 0; col < buffer.Width; col++)
            {
                var x = xMin + (xMax - xMin) * col / (buffer.Width - 1);
                buffer.SetPixel(col, row, PixelColor(x, y, c.Real, c.Imaginary));
            }
        });
    }

    private uint PixelColor(double x, double y, double cr, double ci)
    {
        double zr = x, zi = y;
        double zr2 = zr * zr, zi2 = zi * zi;
        var n = 0;
        while (zr2 + zi2 <= _escapeRadius2 && n < MaxIterations)
        {
            zi = 2.0 * zr * zi + ci;
            zr = zr2 - zi2 + cr;
            zr2 = zr * zr;
            zi2 = zi * zi;
            n++;
        }

        if (n >= MaxIterations)
        {
            return ColorFunction(0.0);
        }

        var smooth = n + 1 - Math.Log2(0.5 * Math.Log(zr2 + zi2));
        var d = Math.Clamp(smooth / MaxIterations, 0.0, 1.0);
        return ColorFunction(d);
    }
}
