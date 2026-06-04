using System.Numerics;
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

    private static readonly MultipleGradient _gradient = new(
        new(0.00, new(0, 0, 0)),
        new(0.16, new(32, 16, 96)),
        new(0.42, new(0, 128, 255)),
        new(0.64, new(255, 64, 128)),
        new(0.86, new(255, 200, 64)),
        new(1.00, new(255, 255, 255)));

    private const int MaxIterations = 120;
    private const double EscapeRadius = 2.0;
    private const double YMin = -1.2;
    private const double YMax = 1.2;

    private static readonly double _xRange = (YMax - YMin) * VirtualWidth / VirtualHeight;
    private static readonly double _xMin = 0.0 - _xRange / 2;
    private static readonly double _xMax = 0.0 + _xRange / 2;

    private static readonly JuliaRenderer _julia = new(MaxIterations, EscapeRadius, _gradient.LookupUint);

    private static readonly TimeSpan _animationTime = TimeSpan.FromSeconds(5);
    private static readonly Complex[] _keyframes =
    [
        new(-0.5125, 0.5213),
        new(-0.8, 0.156),
        new(-0.7, 0.27015),
        new(0.285, 0.01),
        new(-0.4, 0.6),
        new(-0.835, -0.2321),
        new(-0.75, 0.11),
    ];

    private static double _time;

    private static bool _showFps = true;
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

    public static void Main()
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
                if (key == Key.Escape || key == Key.Q)
                {
                    _window.Close();
                }
                if (key == Key.F2)
                {
                    _showFps = !_showFps;
                }
            };

        _vao = _gl.GenVertexArray();

        _texture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _texture);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8,
            (uint)VirtualWidth, (uint)VirtualHeight, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, ReadOnlySpan<byte>.Empty);

        _shader = BuildShader(VertSrc, FragSrc);
    }

    private static void OnUpdate(double dt)
    {
        _time += dt;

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
        DrawScene(_time);

        _gl.BindTexture(TextureTarget.Texture2D, _texture);
        _gl.TexSubImage2D(TextureTarget.Texture2D, 0, 0, 0,
            VirtualWidth, VirtualHeight,
            PixelFormat.Rgba, PixelType.UnsignedByte, _buffer.GetBytes());

        // Blit fullscreen quad
        _gl.Viewport(0, 0, (uint)_window.Size.X, (uint)_window.Size.Y);
        _gl.UseProgram(_shader);
        _gl.BindVertexArray(_vao);
        _gl.DrawArrays(PrimitiveType.TriangleStrip, 0, 4);
    }

    private static void DrawScene(double time)
    {
        _buffer.Clear(Color.Black);

        var keyframe = (int)(time / _animationTime.TotalSeconds) % _keyframes.Length;
        var d = (time % _animationTime.TotalSeconds) / _animationTime.TotalSeconds;
        var prevKeyframe = _keyframes[keyframe];
        var nextKeyframe = _keyframes[(keyframe + 1) % _keyframes.Length];
        var c = Lerp(EaseInOutQuad(d), prevKeyframe, nextKeyframe);

        _julia.Render(_buffer, _xMin, _xMax, YMin, YMax, c);

        if (_showFps)
        {
            _buffer.DrawStringShadow(2, 2, $"FPS:{_fps}", Color.Green);
        }
    }

    static Complex Lerp(double distance, Complex a, Complex b) =>
        a + (b - a) * Math.Clamp(distance, 0.0, 1.0);

    static double EaseInOutQuad(double d) =>
        d < 0.5
            ? 2 * d * d
            : 1 - (-2 * d + 2) * (-2 * d + 2) / 2;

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
