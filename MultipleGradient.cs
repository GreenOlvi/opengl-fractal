using System.Runtime.InteropServices;
using static Silk.RgbExtensions;

namespace Silk;

public readonly record struct ColourAnchor(double Position, Rgb Colour);

public sealed class MultipleGradient(params ColourAnchor[] Anchors)
{
    public const int LutSize = 1024;

    private readonly uint[] _lut = BuildLut(Anchors);

    public uint LookupUint(double distance) => _lut[(int)(Math.Clamp(distance, 0.0, 1.0) * (LutSize - 1))];

    public ReadOnlySpan<byte> GetLutBytes() => MemoryMarshal.AsBytes(_lut.AsSpan());

    private static uint[] BuildLut(ColourAnchor[] anchors)
    {
        var lut = new uint[LutSize];
        for (var i = 0; i < LutSize; i++)
        {
            lut[i] = Color.FromRgb(Compute(anchors, i / (double)(LutSize - 1)));
        }
        return lut;
    }

    public Rgb ColourFor(double distance) => Compute(Anchors, distance);

    private static Rgb Compute(ColourAnchor[] anchors, double distance)
    {
        if (distance <= 0.0) return anchors[0].Colour;
        if (distance >= 1.0) return anchors[^1].Colour;

        for (var i = 1; i < anchors.Length; i++)
        {
            if (distance <= anchors[i].Position)
            {
                var left = anchors[i - 1];
                var right = anchors[i];
                var f = (distance - left.Position) / (right.Position - left.Position);
                return LerpRgb(left.Colour, right.Colour, f);
            }
        }

        return anchors[^1].Colour;
    }
}
