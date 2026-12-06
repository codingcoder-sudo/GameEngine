using Physics2D.Math;

namespace Game2D;

/// <summary>One sprite-batch vertex: screen-space position (z = depth), atlas UV, tint.</summary>
public readonly record struct SpriteVertex(Vec3 Position, Vec2 Uv, System.Numerics.Vector4 Color)
{
    /// <summary>Convenience for tests / the GL backend: position with depth 0.</summary>
    public static SpriteVertex At(Vec2 position, Vec2 uv, System.Numerics.Vector4 color) =>
        new(new Vec3(position.X, position.Y, 0f), uv, color);
}

/// <summary>3-component vector used for batch vertex positions (x, y, depth).</summary>
public readonly record struct Vec3(float X, float Y, float Z);

/// <summary>
/// Batches sprite draw calls into vertex/index buffers for a single textured
/// draw per flush. This is the geometry core only — no GL. The M4c backend
/// uploads <see cref="Vertices"/>/<see cref="Indices"/> and flushes; overflow
/// past <c>maxQuads</c> throws so the backend can size buffers correctly.
/// <para>
/// Positions and sizes are in the same space: world meters when a
/// <see cref="Camera"/> is passed to <see cref="Draw"/>, raw pixels otherwise.
/// A null size falls back to the atlas region's pixel size (converted to world
/// meters via the camera when one is given).
/// </para>
/// </summary>
public sealed class SpriteBatch
{
    private readonly List<SpriteVertex> _vertices = new();
    private readonly List<uint> _indices = new();
    private readonly int _maxQuads;

    /// <summary>Maximum quads before <see cref="Draw"/> throws (buffer sizing hint for the backend).</summary>
    public int MaxQuads => _maxQuads;

    /// <summary>Quads emitted since the last <see cref="Begin"/>.</summary>
    public int QuadCount => _vertices.Count / 4;

    /// <summary>Emitted vertex buffer (read-only view for the GL backend).</summary>
    public IReadOnlyList<SpriteVertex> Vertices => _vertices;

    /// <summary>Emitted index buffer (triangle list, two triangles per quad).</summary>
    public IReadOnlyList<uint> Indices => _indices;

    public SpriteBatch(int maxQuads = 1024)
    {
        if (maxQuads <= 0) throw new ArgumentOutOfRangeException(nameof(maxQuads));
        _maxQuads = maxQuads;
    }

    /// <summary>Clear all buffers. Call once per frame before drawing.</summary>
    public void Begin()
    {
        _vertices.Clear();
        _indices.Clear();
    }

    /// <summary>Mark the buffer complete. The GL backend flushes here; the geometry core keeps the data.</summary>
    public void End()
    {
        // Geometry-only build: nothing to finalize. Kept so the M4c backend can
        // override/extend without changing call sites.
    }

    /// <summary>
    /// Queue a sprite quad.
    /// </summary>
    /// <param name="atlas">Atlas containing <paramref name="region"/>.</param>
    /// <param name="region">Region name (UV source).</param>
    /// <param name="position">Top-left corner in the active space (world meters with a camera, else pixels).</param>
    /// <param name="size">Quad size in the active space; null = region pixel size.</param>
    /// <param name="rotationRadians">Rotation around the quad center.</param>
    /// <param name="scale">Uniform scale multiplier on <paramref name="size"/>.</param>
    /// <param name="tint">Color multiplied into the texture; default opaque white.</param>
    /// <param name="depth">Vertex z (draw order hint for the shader).</param>
    /// <param name="camera">When set, converts <paramref name="position"/>/<paramref name="size"/> from world meters.</param>
    public void Draw(
        TextureAtlas atlas,
        string region,
        Vec2 position,
        Vec2? size = null,
        float rotationRadians = 0f,
        float scale = 1f,
        System.Numerics.Vector4? tint = null,
        float depth = 0f,
        Camera? camera = null)
    {
        if (atlas is null) throw new ArgumentNullException(nameof(atlas));
        if (!atlas.TryGetRegion(region, out var r))
            throw new KeyNotFoundException($"Atlas region '{region}' not found.");
        if (QuadCount >= _maxQuads)
            throw new InvalidOperationException(
                $"SpriteBatch overflow: capacity {_maxQuads} quads exceeded. Increase maxQuads or flush before drawing more.");

        // Resolve size in the active space: pixels when no camera, world meters
        // scaled by the camera when one is given.
        Vec2 sizeActive = size
            ?? new Vec2(r.Width / (camera?.Scale ?? 1f), r.Height / (camera?.Scale ?? 1f));
        if (camera is not null) sizeActive *= camera.Scale;
        sizeActive *= scale;

        // Position in the active space.
        Vec2 posActive = camera is not null ? camera.WorldToScreen(position) : position;

        // Quad corners around the center, rotated, in screen/Y-down order.
        var (min, max) = atlas.GetRegionUv(region);
        Vec2 center = posActive + sizeActive * 0.5f;
        float cos = System.MathF.Cos(rotationRadians);
        float sin = System.MathF.Sin(rotationRadians);

        Vec2[] localCorners =
        {
            new(-0.5f, -0.5f), // top-left
            new(+0.5f, -0.5f), // top-right
            new(+0.5f, +0.5f), // bottom-right
            new(-0.5f, +0.5f), // bottom-left
        };
        Vec2[] uvs =
        {
            min,
            new(max.X, min.Y),
            max,
            new(min.X, max.Y),
        };

        var color = tint ?? new System.Numerics.Vector4(1f, 1f, 1f, 1f);
        uint baseIndex = (uint)_vertices.Count;

        for (int i = 0; i < 4; i++)
        {
            // Rotate the per-axis corner offset around the quad center.
            Vec2 offset = new(
                localCorners[i].X * sizeActive.X * cos - localCorners[i].Y * sizeActive.Y * sin,
                localCorners[i].X * sizeActive.X * sin + localCorners[i].Y * sizeActive.Y * cos);
            _vertices.Add(new SpriteVertex(new Vec3(center.X + offset.X, center.Y + offset.Y, depth), uvs[i], color));
        }

        _indices.AddRange(new[]
        {
            baseIndex, baseIndex + 1, baseIndex + 2,
            baseIndex + 2, baseIndex + 3, baseIndex,
        });
    }
}