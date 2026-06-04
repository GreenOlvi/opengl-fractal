using System.Runtime.InteropServices;

namespace Silk;

/// <summary>
/// CPU-side RGBA pixel buffer. Draw here, then call GetPixels() to upload to the GPU.
/// </summary>
public sealed class PixelBuffer
{
    public int Width { get; }
    public int Height { get; }

    private readonly uint[] _pixels;

    public PixelBuffer(int width, int height)
    {
        Width = width;
        Height = height;
        _pixels = new uint[width * height];
    }

    public void Clear(uint color = 0xFF000000) => _pixels.AsSpan().Fill(color);

    public void SetPixel(int x, int y, uint color)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
        _pixels[y * Width + x] = color;
    }

    public uint GetPixel(int x, int y) =>
        ((uint)x >= (uint)Width || (uint)y >= (uint)Height) ? 0 : _pixels[y * Width + x];

    // ---- drawing primitives ------------------------------------------------

    public void DrawLine(int x0, int y0, int x1, int y1, uint color)
    {
        int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
        int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;
        while (true)
        {
            SetPixel(x0, y0, color);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    public void DrawRect(int x, int y, int w, int h, uint color)
    {
        DrawLine(x, y, x + w - 1, y, color);
        DrawLine(x, y + h - 1, x + w - 1, y + h - 1, color);
        DrawLine(x, y, x, y + h - 1, color);
        DrawLine(x + w - 1, y, x + w - 1, y + h - 1, color);
    }

    public void FillRect(int x, int y, int w, int h, uint color)
    {
        int x1 = Math.Clamp(x, 0, Width);
        int y1 = Math.Clamp(y, 0, Height);
        int x2 = Math.Clamp(x + w, 0, Width);
        int y2 = Math.Clamp(y + h, 0, Height);
        for (int row = y1; row < y2; row++)
            _pixels.AsSpan(row * Width + x1, x2 - x1).Fill(color);
    }

    public void DrawCircle(int cx, int cy, int r, uint color)
    {
        int x = 0, y = r, d = 3 - 2 * r;
        while (x <= y)
        {
            Plot8(cx, cy, x, y, color);
            if (d < 0) d += 4 * x + 6;
            else { d += 4 * (x - y) + 10; y--; }
            x++;
        }
    }

    private void Plot8(int cx, int cy, int x, int y, uint c)
    {
        SetPixel(cx + x, cy + y, c); SetPixel(cx - x, cy + y, c);
        SetPixel(cx + x, cy - y, c); SetPixel(cx - x, cy - y, c);
        SetPixel(cx + y, cy + x, c); SetPixel(cx - y, cy + x, c);
        SetPixel(cx + y, cy - x, c); SetPixel(cx - y, cy - x, c);
    }

    // ---- text --------------------------------------------------------------

    /// <summary>
    /// Draws a string using the built-in 5×7 bitmap font.
    /// Each character cell is 6 pixels wide (5 + 1 gap), 8 pixels tall (7 + 1 gap).
    /// </summary>
    public void DrawString(int x, int y, string text, uint color)
    {
        int cx = x;
        foreach (char c in text)
        {
            DrawChar(cx, y, c, color);
            cx += BitmapFont.CharWidth + 1;
        }
    }

    /// <summary>Draws a string with a 1-pixel dark shadow for readability.</summary>
    public void DrawStringShadow(int x, int y, string text, uint color)
    {
        DrawString(x + 1, y + 1, text, Color.FromRgba(0, 0, 0, 180));
        DrawString(x, y, text, color);
    }

    private void DrawChar(int x, int y, char c, uint color)
    {
        if (!BitmapFont.Glyphs.TryGetValue(c, out var rows)) return;
        for (int row = 0; row < rows.Length; row++)
        {
            byte bits = rows[row];
            for (int col = 0; col < BitmapFont.CharWidth; col++)
            {
                if ((bits & (1 << (BitmapFont.CharWidth - 1 - col))) != 0)
                    SetPixel(x + col, y + row, color);
            }
        }
    }

    // ---- raw access --------------------------------------------------------

    public ReadOnlySpan<byte> GetBytes() =>
        MemoryMarshal.AsBytes<uint>(_pixels);
}

/// <summary>
/// Minimal 5×7 bitmap font. Each entry is 7 row-bytes; bit 4 = leftmost pixel.
/// </summary>
internal static class BitmapFont
{
    public const int CharWidth  = 5;
    public const int CharHeight = 7;

    public static readonly Dictionary<char, byte[]> Glyphs = new()
    {
        [' '] = [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00],
        ['!'] = [0x04, 0x04, 0x04, 0x04, 0x04, 0x00, 0x04],
        ['.'] = [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x04],
        [':'] = [0x00, 0x04, 0x04, 0x00, 0x04, 0x04, 0x00],
        ['-'] = [0x00, 0x00, 0x00, 0x0E, 0x00, 0x00, 0x00],
        ['0'] = [0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E],
        ['1'] = [0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E],
        ['2'] = [0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F],
        ['3'] = [0x0E, 0x11, 0x01, 0x06, 0x01, 0x11, 0x0E],
        ['4'] = [0x12, 0x12, 0x12, 0x1F, 0x02, 0x02, 0x02],
        ['5'] = [0x1F, 0x10, 0x10, 0x1E, 0x01, 0x01, 0x1E],
        ['6'] = [0x0E, 0x10, 0x10, 0x1E, 0x11, 0x11, 0x0E],
        ['7'] = [0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08],
        ['8'] = [0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E],
        ['9'] = [0x0E, 0x11, 0x11, 0x0F, 0x01, 0x01, 0x0E],
        ['A'] = [0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11],
        ['B'] = [0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E],
        ['C'] = [0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E],
        ['D'] = [0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C],
        ['E'] = [0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F],
        ['F'] = [0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10],
        ['G'] = [0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0E],
        ['H'] = [0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11],
        ['I'] = [0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E],
        ['K'] = [0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11],
        ['L'] = [0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F],
        ['M'] = [0x11, 0x1B, 0x15, 0x11, 0x11, 0x11, 0x11],
        ['N'] = [0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11],
        ['O'] = [0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E],
        ['P'] = [0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10],
        ['R'] = [0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11],
        ['S'] = [0x0E, 0x11, 0x10, 0x0E, 0x01, 0x11, 0x0E],
        ['T'] = [0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04],
        ['U'] = [0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E],
        ['V'] = [0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04],
        ['W'] = [0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11],
        ['X'] = [0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11],
        ['Y'] = [0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04],
        ['Z'] = [0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F],
    };
}

/// <summary>RGBA color helpers — packed as 0xAABBGGRR (matches GL_RGBA on little-endian).</summary>
public static class Color
{
    public static uint FromRgb(byte r, byte g, byte b) => FromRgba(r, g, b, 255);
    public static uint FromRgba(byte r, byte g, byte b, byte a) =>
        (uint)(r | (g << 8) | (b << 16) | (a << 24));

    public static readonly uint Black   = FromRgb(0, 0, 0);
    public static readonly uint White   = FromRgb(255, 255, 255);
    public static readonly uint Red     = FromRgb(255, 0, 0);
    public static readonly uint Green   = FromRgb(0, 255, 0);
    public static readonly uint Blue    = FromRgb(0, 0, 255);
    public static readonly uint Yellow  = FromRgb(255, 255, 0);
    public static readonly uint Cyan    = FromRgb(0, 255, 255);
    public static readonly uint Magenta = FromRgb(255, 0, 255);
}
