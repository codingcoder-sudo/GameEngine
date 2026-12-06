using OpenTK.Graphics.OpenGL;

namespace Game2D.Graphics;

/// <summary>
/// GL backend for <see cref="SpriteBatch"/>: uploads the batched vertices and
/// indices every draw and issues one indexed <c>Triangles</c> draw per call.
/// <para>
/// Contract (mirrors the geometry core): one <see cref="Draw"/> = one textured
/// draw, so all quads queued in the batch must share the given texture. Call
/// <see cref="SpriteBatch.Begin"/> once per frame, queue draws, then draw once
/// per texture used.
/// </para>
/// <para>
/// Buffers are re-uploaded with <see cref="BufferUsageHint.DynamicDraw"/> each
/// draw (driver-managed orphaning); capacity is bounded by
/// <see cref="SpriteBatch.MaxQuads"/>, which the geometry core enforces.
/// All methods must run on the GL thread.
/// </para>
/// </summary>
public sealed class GlSpriteRenderer : IDisposable
{
    private const int AttributePosition = 0;
    private const int AttributeDepth = 1;
    private const int AttributeTexCoord = 2;
    private const int AttributeColor = 3;

    private readonly GlProgram _program;
    private readonly uint _vao;
    private readonly uint _vbo;
    private readonly uint _ebo;
    private readonly int _projectionLocation;
    private readonly int _textureLocation;

    private float[] _projection = System.Array.Empty<float>();
    private int _projectionWidth;
    private int _projectionHeight;
    private bool _disposed;

    public GlSpriteRenderer()
    {
        _program = GlProgram.CompileLink(SpriteShader.VertexSource, SpriteShader.FragmentSource);
        _projectionLocation = _program.GetUniformLocation("uProjection");
        _textureLocation = _program.GetUniformLocation("uTexture");

        GL.GenVertexArrays(1, out _vao);
        GL.GenBuffers(1, out _vbo);
        GL.GenBuffers(1, out _ebo);

        // Attribute pointers are state of the VAO: set them up once, here.
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);

        int stride = RenderMath.SpriteVertexStrideBytes;
        GL.EnableVertexAttribArray(AttributePosition);
        GL.VertexAttribPointer(AttributePosition, 2, VertexAttribPointerType.Float, false, stride, 0);
        GL.EnableVertexAttribArray(AttributeDepth);
        GL.VertexAttribPointer(AttributeDepth, 1, VertexAttribPointerType.Float, false, stride, 8);
        GL.EnableVertexAttribArray(AttributeTexCoord);
        GL.VertexAttribPointer(AttributeTexCoord, 2, VertexAttribPointerType.Float, false, stride, 12);
        GL.EnableVertexAttribArray(AttributeColor);
        GL.VertexAttribPointer(AttributeColor, 4, VertexAttribPointerType.Float, false, stride, 20);

        GL.BindVertexArray(0);
    }

    /// <summary>
    /// Uploads the batch's geometry and draws it textured with
    /// <paramref name="texture"/>. No-op when the batch holds no quads.
    /// </summary>
    /// <param name="texture">Atlas texture every queued region belongs to; uploaded lazily.</param>
    /// <param name="batch">Geometry core holding the queued quads.</param>
    /// <param name="viewportWidth">Viewport width in pixels (projection source).</param>
    /// <param name="viewportHeight">Viewport height in pixels (projection source).</param>
    public void Draw(Texture2D texture, SpriteBatch batch, int viewportWidth, int viewportHeight)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (texture is null) throw new ArgumentNullException(nameof(texture));
        if (batch is null) throw new ArgumentNullException(nameof(batch));
        if (batch.QuadCount == 0) return;

        texture.EnsureUploaded();

        float[] vertexData = RenderMath.PackSpriteVertices(batch.Vertices);
        uint[] indexData = new uint[batch.Indices.Count];
        for (int i = 0; i < indexData.Length; i++)
            indexData[i] = batch.Indices[i];

        // Straight-alpha blending, no depth (2D painter's order via queue order).
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.Disable(EnableCap.DepthTest);

        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, vertexData.Length * sizeof(float), vertexData, BufferUsageHint.DynamicDraw);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indexData.Length * sizeof(uint), indexData, BufferUsageHint.DynamicDraw);

        _program.Use();
        if (_projection.Length != 16 || viewportWidth != _projectionWidth || viewportHeight != _projectionHeight)
        {
            _projection = RenderMath.ScreenToClipOrtho(viewportWidth, viewportHeight);
            _projectionWidth = viewportWidth;
            _projectionHeight = viewportHeight;
        }
        GL.UniformMatrix4(_projectionLocation, 1, false, _projection);
        GL.Uniform1(_textureLocation, 0);

        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, texture.Handle);

        GL.DrawElements(PrimitiveType.Triangles, indexData.Length, DrawElementsType.UnsignedInt, (IntPtr)0);
        GL.BindVertexArray(0);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        GL.DeleteVertexArray(_vao);
        GL.DeleteBuffer(_vbo);
        GL.DeleteBuffer(_ebo);
        _program.Dispose();
    }
}