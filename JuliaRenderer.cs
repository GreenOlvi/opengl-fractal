using System.Numerics;

namespace Silk;

public sealed class JuliaRenderer(int MaxIterations, double EscapeRadius, Func<double, Rgb> ColorFunction)
{
    public void Render(PixelBuffer buffer, double xMin, double xMax, double yMin, double yMax, Complex c)
    {
        for (var row = 0; row < buffer.Height; row++)
        {
            var y = yMin + (yMax - yMin) * row / buffer.Height;
            for (var col = 0; col < buffer.Width; col++)
            {
                var x = xMin + (xMax - xMin) * col / (buffer.Width - 1);
                buffer.SetPixel(col, row, PixelColor(x, y, c));
            }
        }
    }

    private Rgb PixelColor(double x, double y, Complex c)
    {
        var z = new Complex(x, y);
        var n = 0;
        while (z.Magnitude <= EscapeRadius && n < MaxIterations)
        {
            z = z * z + c;
            n++;
        }

        if (n >= MaxIterations)
        {
            return ColorFunction(0.0);
        }

        var smooth = n + 1 - Math.Log2(0.5 * Math.Log(z.Magnitude));
        var d = Math.Clamp(smooth / MaxIterations, 0.0, 1.0);
        return ColorFunction(d);
    }

}
