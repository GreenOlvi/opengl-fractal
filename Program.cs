using System.Numerics;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace Silk;

internal static class Program
{
    private const int MaxIterations = 100;
    private const double YMin = -1.2;
    private const double YMax = 1.2;

    private static IWindow _window = null!;
    private static GL _gl = null!;
    private static uint _vao;
    private static uint _shader;
    private static uint _gradientTexture;
    private static uint _hudTexture;
    private static PixelBuffer _hud = null!;
    private static int _locC;
    private static int _locWindowSize;
    private static int _locXMin;
    private static int _locXMax;
    private static int _locHudVisible;
    private static bool _showHud = true;

    private const int HudWidth = 72;
    private const int HudHeight = 12;

    private static readonly MultipleGradient _gradient = new(
        new(0.00, new(0, 0, 0)),
        new(0.12, new(10, 0, 30)),
        new(0.30, new(80, 0, 200)),
        new(0.50, new(0, 255, 220)),
        new(0.65, new(255, 0, 150)),
        new(0.82, new(200, 255, 0)),
        new(1.00, new(255, 255, 255)));

    private static readonly TimeSpan _animationTime = TimeSpan.FromSeconds(10);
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
    private static double _fpsTimer;
    private static int _frameCount;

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
    private const string JuliaSrc = """
        #version 330 core
        in vec2 vUv;
        uniform vec2  uC;
        uniform float uXMin;
        uniform float uXMax;
        uniform float uYMin;
        uniform float uYMax;
        uniform int   uMaxIterations;
        uniform float uEscapeRadius2;
        uniform sampler2D uGradient;
        uniform sampler2D uHud;
        uniform vec2      uHudSize;
        uniform vec2      uWindowSize;
        uniform float     uHudVisible;
        out vec4 fragColor;

        void main() {
            vec2 z = vec2(
                uXMin + vUv.x * (uXMax - uXMin),
                uYMin + vUv.y * (uYMax - uYMin));

            int n = 0;
            for (int i = 0; i < uMaxIterations; i++) {
                if (dot(z, z) > uEscapeRadius2) break;
                z = vec2(z.x * z.x - z.y * z.y + uC.x,
                    2.0 * z.x * z.y + uC.y);
                n = i + 1;
            }

            float d;
            if (n >= uMaxIterations) {
                d = 0.0;
            } else {
                float smoothN = float(n) + 1.0 - log2(0.5 * log(dot(z, z)));
                d = clamp(smoothN / float(uMaxIterations), 0.0, 1.0);
            }

            fragColor = texture(uGradient, vec2(d, 0.5));

            // Composite HUD over the top-left corner, alpha-blended
            vec2 px = vUv * uWindowSize;
            if (px.x < uHudSize.x && px.y < uHudSize.y) {
                vec4 hud = texture(uHud, px / uHudSize);
                fragColor = mix(fragColor, hud, hud.a * uHudVisible);
            }
        }
        """;

    // language=glsl
    private const string MandelbrotSrc = """
        #version 330 core
        in vec2 vUv;
        uniform float uXMin;
        uniform float uXMax;
        uniform float uYMin;
        uniform float uYMax;
        uniform int   uMaxIterations;
        uniform float uEscapeRadius2;
        uniform sampler2D uGradient;
        uniform sampler2D uHud;
        uniform vec2      uHudSize;
        uniform vec2      uWindowSize;
        uniform float     uHudVisible;
        out vec4 fragColor;

        void main() {
            vec2 c = vec2(
                uXMin + vUv.x * (uXMax - uXMin),
                uYMin + vUv.y * (uYMax - uYMin));

            vec2 z = vec2(.0, .0);

            int n = 0;
            for (int i = 0; i < uMaxIterations; i++) {
                if (dot(z, z) > uEscapeRadius2) break;
                z = vec2(z.x * z.x - z.y * z.y + c.x,
                    2.0 * z.x * z.y + c.y);
                n = i + 1;
            }

            float d;
            if (n >= uMaxIterations) {
                d = 0.0;
            } else {
                float smoothN = float(n) + 1.0 - log2(0.5 * log(dot(z, z)));
                d = clamp(smoothN / float(uMaxIterations), 0.0, 1.0);
            }

            fragColor = texture(uGradient, vec2(d, 0.5));

            // Composite HUD over the top-left corner, alpha-blended
            vec2 px = vUv * uWindowSize;
            if (px.x < uHudSize.x && px.y < uHudSize.y) {
                vec4 hud = texture(uHud, px / uHudSize);
                fragColor = mix(fragColor, hud, hud.a * uHudVisible);
            }
        }
        """;

    public static void Main()
    {
        var options = WindowOptions.Default with
        {
            Size = new Vector2D<int>(1024, 768),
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

        var input = _window.CreateInput();
        foreach (var kb in input.Keyboards)
            kb.KeyDown += (_, key, _) =>
            {
                if (key == Key.Escape || key == Key.Q) _window.Close();
                if (key == Key.F2)
                {
                    _showHud = !_showHud;
                    _gl.Uniform1(_locHudVisible, _showHud ? 1.0f : 0.0f);
                }
            };

        _vao = _gl.GenVertexArray();
        _shader = BuildShader(VertSrc, MandelbrotSrc);

        // Upload the gradient LUT as a 1×LutSize texture — done once, never changes
        _gradientTexture = _gl.GenTexture();
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, _gradientTexture);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8,
            (uint)MultipleGradient.LutSize, 1, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, _gradient.GetLutBytes());

        // Set uniforms that are constant for the lifetime of the app
        _gl.UseProgram(_shader);
        _gl.Uniform1(_gl.GetUniformLocation(_shader, "uGradient"), 0);
        _gl.Uniform1(_gl.GetUniformLocation(_shader, "uYMin"), (float)YMin);
        _gl.Uniform1(_gl.GetUniformLocation(_shader, "uYMax"), (float)YMax);

        _locXMin = _gl.GetUniformLocation(_shader, "uXMin");
        _locXMax = _gl.GetUniformLocation(_shader, "uXMax");
        _window.Resize += OnResize;
        OnResize(_window.Size);
        _gl.Uniform1(_gl.GetUniformLocation(_shader, "uMaxIterations"), MaxIterations);
        _gl.Uniform1(_gl.GetUniformLocation(_shader, "uEscapeRadius2"), 4.0f); // EscapeRadius² = 2² = 4

        // HUD — texture unit 1, updated once per second
        _hud = new PixelBuffer(HudWidth, HudHeight);
        _hudTexture = _gl.GenTexture();
        _gl.ActiveTexture(TextureUnit.Texture1);
        _gl.BindTexture(TextureTarget.Texture2D, _hudTexture);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8,
            (uint)HudWidth, (uint)HudHeight, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, ReadOnlySpan<byte>.Empty);

        _gl.Uniform1(_gl.GetUniformLocation(_shader, "uHud"), 1);
        _gl.Uniform2(_gl.GetUniformLocation(_shader, "uHudSize"), (float)HudWidth, (float)HudHeight);

        _locC = _gl.GetUniformLocation(_shader, "uC");
        _locWindowSize = _gl.GetUniformLocation(_shader, "uWindowSize");
        _locHudVisible = _gl.GetUniformLocation(_shader, "uHudVisible");
        _gl.Uniform1(_locHudVisible, 1.0f);
    }

    private static void OnResize(Vector2D<int> size)
    {
        var xRange = (YMax - YMin) * size.X / size.Y;
        _gl.UseProgram(_shader);
        _gl.Uniform1(_locXMin, (float)(-xRange / 2.0));
        _gl.Uniform1(_locXMax, (float)(xRange / 2.0));
    }

    private static void OnUpdate(double dt)
    {
        _time += dt;
        _frameCount++;
        _fpsTimer += dt;
        if (_fpsTimer >= 1.0)
        {
            _hud.Clear(0);
            _hud.DrawStringShadow(2, 2, $"FPS:{_frameCount}", Color.Green);

            _gl.ActiveTexture(TextureUnit.Texture1);
            _gl.BindTexture(TextureTarget.Texture2D, _hudTexture);
            _gl.TexSubImage2D(TextureTarget.Texture2D, 0, 0, 0,
                (uint)HudWidth, (uint)HudHeight,
                PixelFormat.Rgba, PixelType.UnsignedByte, _hud.GetBytes());

            _frameCount = 0;
            _fpsTimer -= 1.0;
        }
    }

    private static void OnRender(double dt)
    {
        var segment = (int)(_time / _animationTime.TotalSeconds) % _keyframes.Length;
        var t = (_time % _animationTime.TotalSeconds) / _animationTime.TotalSeconds;
        var c = Lerp(EaseInOutQuad(t), _keyframes[segment], _keyframes[(segment + 1) % _keyframes.Length]);

        _gl.Viewport(0, 0, (uint)_window.Size.X, (uint)_window.Size.Y);
        _gl.UseProgram(_shader);
        _gl.Uniform2(_locC, (float)c.Real, (float)c.Imaginary);
        _gl.Uniform2(_locWindowSize, (float)_window.Size.X, (float)_window.Size.Y);
        _gl.BindVertexArray(_vao);
        _gl.DrawArrays(PrimitiveType.TriangleStrip, 0, 4);
    }

    static Complex Lerp(double t, Complex a, Complex b) =>
        a + (b - a) * Math.Clamp(t, 0.0, 1.0);

    static double EaseInOutQuad(double t) =>
        t < 0.5
            ? 2 * t * t
            : 1 - (-2 * t + 2) * (-2 * t + 2) / 2;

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
