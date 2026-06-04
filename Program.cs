using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace Silk;

internal static class Program
{
    private const int VirtualWidth = 320;
    private const int VirtualHeight = 240;

    private static IWindow _window = null!;
    private static GL _gl = null!;

    private static PixelBuffer _buffer = null!;
    private static uint _texture;
    private static uint _vao;
    private static uint _shader;

    private static double _time;

    // FPS counter
    private static bool _showFps = true;   // toggle with F2
    private static double _fpsTimer;
    private static int _frameCount;
    private static int _fps;

    // language=glsl
    private const string VertSrc = """
        #version 330 core
        const vec2 pos[4] = vec2[](
            vec2(-1,-1), vec2(1,-1), vec2(-1,1), vec2(1,1)
        );
        const vec2 uv[4] = vec2[](
            vec2(0,1), vec2(1,1), vec2(0,0), vec2(1,0)
        );
        out vec2 vUv;
        void main() {
            vUv = uv[gl_VertexID];
            gl_Position = vec4(pos[gl_VertexID], 0, 1);
        }
        """;

    // language=glsl
    private const string FragSrc = """
        #version 330 core
        in vec2 vUv;
        uniform sampler2D uTex;
        out vec4 fragColor;
        void main() {
            fragColor = texture(uTex, vUv);
        }
        """;

    public static void Main(string[] args)
    {
        var options = WindowOptions.Default with
        {
            Size = new Vector2D<int>(VirtualWidth * 3, VirtualHeight * 3),
            Title = "Pixel Renderer",
        };

        _window = Window.Create(options);
        _window.Load += OnLoad;
        _window.Update += OnUpdate;
        _window.Render += OnRender;
        _window.Run();
    }

    private static void OnLoad()
    {
        _gl = _window.CreateOpenGL();
        _buffer = new PixelBuffer(VirtualWidth, VirtualHeight);

        var input = _window.CreateInput();
        foreach (var kb in input.Keyboards)
            kb.KeyDown += (_, key, _) =>
            {
                if (key == Key.Escape) _window.Close();
                if (key == Key.F2) _showFps = !_showFps;
            };

        // Fullscreen quad — no vertex data needed, positions are in the shader
        _vao = _gl.GenVertexArray();

        // Texture
        _texture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _texture);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8,
            (uint)VirtualWidth, (uint)VirtualHeight, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, ReadOnlySpan<byte>.Empty);

        // Shader
        _shader = BuildShader(VertSrc, FragSrc);
    }

    private static void OnUpdate(double dt)
    {
        _time += dt;

        // Update FPS once per second
        _frameCount++;
        _fpsTimer += dt;
        if (_fpsTimer >= 1.0)
        {
            _fps = _frameCount;
            _frameCount = 0;
            _fpsTimer -= 1.0;
        }
    }

    private static void OnRender(double dt)
    {
        // --- draw your scene here ---
        DrawScene(_time);
        // ----------------------------

        // Upload pixel buffer to texture
        _gl.BindTexture(TextureTarget.Texture2D, _texture);
        _gl.TexSubImage2D(TextureTarget.Texture2D, 0, 0, 0,
            (uint)VirtualWidth, (uint)VirtualHeight,
            PixelFormat.Rgba, PixelType.UnsignedByte, _buffer.GetBytes());

        // Blit fullscreen quad
        _gl.Viewport(0, 0, (uint)_window.Size.X, (uint)_window.Size.Y);
        _gl.UseProgram(_shader);
        _gl.BindVertexArray(_vao);
        _gl.DrawArrays(PrimitiveType.TriangleStrip, 0, 4);
    }

    // -------------------------------------------------------------------------
    // Your drawing code goes here
    // -------------------------------------------------------------------------
    private static void DrawScene(double time)
    {
        _buffer.Clear(Color.Black);

        // Animated background grid
        for (int y = 0; y < VirtualHeight; y += 16)
            _buffer.DrawLine(0, y, VirtualWidth - 1, y, Color.FromRgb(30, 30, 80));
        for (int x = 0; x < VirtualWidth; x += 16)
            _buffer.DrawLine(x, 0, x, VirtualHeight - 1, Color.FromRgb(30, 30, 80));

        // Bouncing ball
        double bx = (Math.Sin(time * 1.3) * 0.5 + 0.5) * (VirtualWidth - 20) + 10;
        double by = (Math.Sin(time * 0.9) * 0.5 + 0.5) * (VirtualHeight - 20) + 10;
        _buffer.DrawCircle((int)bx, (int)by, 8, Color.Yellow);
        _buffer.FillRect((int)bx - 6, (int)by - 6, 12, 12, Color.FromRgb(200, 180, 0));

        // Rotating line star
        int cx = VirtualWidth / 2, cy = VirtualHeight / 2;
        for (int i = 0; i < 8; i++)
        {
            double angle = time + i * Math.PI / 4;
            int ex = cx + (int)(Math.Cos(angle) * 40);
            int ey = cy + (int)(Math.Sin(angle) * 40);
            _buffer.DrawLine(cx, cy, ex, ey, Color.Cyan);
        }

        // Border
        _buffer.DrawRect(0, 0, VirtualWidth, VirtualHeight, Color.White);

        // FPS overlay (toggle with F2)
        if (_showFps)
            _buffer.DrawStringShadow(2, 2, $"FPS:{_fps}", Color.Green);
    }

    // -------------------------------------------------------------------------

    private static uint BuildShader(string vertSrc, string fragSrc)
    {
        uint vert = _gl.CreateShader(ShaderType.VertexShader);
        _gl.ShaderSource(vert, vertSrc);
        _gl.CompileShader(vert);
        CheckShader(vert);

        uint frag = _gl.CreateShader(ShaderType.FragmentShader);
        _gl.ShaderSource(frag, fragSrc);
        _gl.CompileShader(frag);
        CheckShader(frag);

        uint prog = _gl.CreateProgram();
        _gl.AttachShader(prog, vert);
        _gl.AttachShader(prog, frag);
        _gl.LinkProgram(prog);

        _gl.DeleteShader(vert);
        _gl.DeleteShader(frag);
        return prog;
    }

    private static void CheckShader(uint shader)
    {
        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out int status);
        if (status == 0)
            throw new Exception(_gl.GetShaderInfoLog(shader));
    }
}
