using static Silk.RgbExtensions;

namespace Silk;

public readonly record struct ColourAnchor(double Position, Rgb Colour);

public sealed class MultipleGradient(params ColourAnchor[] Anchors)
{
    public Rgb ColourFor(double distance)
    {
        if (distance <= 0.0)
        {
            return Anchors[0].Colour;
        }

        if (distance >= 1.0)
        {
            return Anchors[^1].Colour;
        }

        for (var i = 1; i < Anchors.Length; i++)
        {
            if (distance <= Anchors[i].Position)
            {
                var left = Anchors[i - 1];
                var right = Anchors[i];
                var f = (distance - left.Position) / (right.Position - left.Position);
                return LerpRgb(left.Colour, right.Colour, f);
            }
        }

        return Anchors[^1].Colour;
    }
}
