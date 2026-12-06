using OpenTK.Graphics.OpenGL;
using Physics2D;

namespace Game2D.Graphics;

/// <summary>
/// GL renderer for the physics debug-draw sink: builds screen-space segments
/// via <see cref="DebugDrawGeometry"/> and submits them as one
/// <c>GL.Lines</c> draw per frame from a single dynamic VBO.
/// <para>
/// Line width is 1 px — OpenGL 3.3 core does not guarantee wider lines. Colors
/// are baked per vertex (one color per debug category), blend on, depth off.
/// All methods must run on the GL thread.
/// </para>
/// </summary>
public sealed class DebugDrawRenderer : IDisposable
{
    /// <summary>Floats per vertex: x, y, r, g, b, a.</summary>
    private const int VertexFloatCount = 6;
    private const int VertexStrideBytes = VertexFloatCount * 4;

    private readonly GlProgram _program;
    private readonly uint _vao;
    private readonly uint _vbo;
    private readonly int _projectionLocation;

    private float[] _projection = System.Array.Empty<float>();
    private int _projectionWidth;
    private int _projectionHeight;
    private bool _disposed;

    public DebugDrawRenderer()
    {
        _program = GlProgram.CompileLink(DebugShader.VertexSource, DebugShader.FragmentSource);
        _projectionLocation = _program.GetUniformLocation("uProjection");

        GL.GenVertexArrays(1, out _vao);
        GL.GenBuffers(1, out _vbo);

        // Attribute pointers are VAO state: configure once, here.
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, VertexStrideBytes, 0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false, VertexStrideBytes, 8);
        GL.BindVertexArray(0);
    }

    /// <summary>
    /// Renders <paramref name="data"/> (filled by <c>World.Step</c> while
    /// debug draw is enabled) through <paramref name="camera"/>. No-op when
    /// the sink holds nothing.
    /// </summary>
    public void Draw(DebugDrawData data, Camera camera, int viewportWidth, int viewportHeight)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (data is null) throw new ArgumentNullException(nameof(data));
        if (camera is null) throw new ArgumentNullException(nameof(camera));

        List<DebugSegment> segments = DebugDrawGeometry.Build(data, camera);
        if (segments.Count == 0) return;

        // Pack [x, y, r, g, b, a] per vertex, two vertices per segment.
        float[] vertexData = new float[segments.Count * 2 * VertexFloatCount];
        int o = 0;
        foreach (DebugSegment segment in segments)
        {
            vertexData[o++] = segment.Start.X;
            vertexData[o++] = segment.Start.Y;
            vertexData[o++] = segment.Color.X;
            vertexData[o++] = segment.Color.Y;
            vertexData[o++] = segment.Color.Z;
            vertexData[o++] = segment.Color.W;

            vertexData[o++] = segment.End.X;
            vertexData[o++] = segment.End.Y;
            vertexData[o++] = segment.Color.X;
            vertexData[o++] = segment.Color.Y;
            vertexData[o++] = segment.Color.Z;
            vertexData[o++] = segment.Color.W;
        }

        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.Disable(EnableCap.DepthTest);

        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, vertexData.Length * sizeof(float), vertexData, BufferUsageHint.DynamicDraw);

        _program.Use();
        if (_projection.Length != 16 || viewportWidth != _projectionWidth || viewportHeight != _projectionHeight)
        {
            _projection = RenderMath.ScreenToClipOrtho(viewportWidth, viewportHeight);
            _projectionWidth = viewportWidth;
            _projectionHeight = viewportHeight;
        }
        GL.UniformMatrix4(_projectionLocation, 1, false, _projection);

        GL.DrawArrays(PrimitiveType.Lines, 0, segments.Count * 2);
        GL.BindVertexArray(0);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        GL.DeleteVertexArray(_vao);
        GL.DeleteBuffer(_vbo);
        _program.Dispose();
    }
}