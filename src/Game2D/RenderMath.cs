using Physics2D.Math;

namespace Game2D;

/// <summary>
/// Pure render math shared by the M4c GL backend: the screen-&gt;clip
/// orthographic projection, sprite vertex packing, and circle tessellation.
/// Deterministic float math with no GL calls, so it is unit-testable headless.
/// </summary>
public static class RenderMath
{
    /// <summary>Floats per packed sprite vertex: x, y, z, u, v, r, g, b, a.</summary>
    public const int SpriteVertexFloatCount = 9;

    /// <summary>Byte stride of one packed sprite vertex (9 floats * 4 bytes).</summary>
    public const int SpriteVertexStrideBytes = SpriteVertexFloatCount * 4;

    /// <summary>
    /// Column-major (OpenGL) 4x4 orthographic matrix mapping screen pixels
    /// (origin top-left, Y-down) to clip space (Y-up). The batched geometry is
    /// already in screen space, so this is a plain screen-&gt;clip transform, not
    /// a view-projection:
    /// <list type="bullet">
    /// <item>clipX = (2 / width) * x - 1</item>
    /// <item>clipY = 1 - (2 / height) * y  (flips Y-down to Y-up)</item>
    /// <item>clipZ = z (passed through; depth test is off in v1)</item>
    /// <item>clipW = 1</item>
    /// </list>
    /// </summary>
    public static float[] ScreenToClipOrtho(int width, int height)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

        // Column-major layout: m[col * 4 + row].
        var m = new float[16];
        m[0] = 2f / width;    // x scale
        m[5] = -2f / height;  // y scale (negative = Y flip)
        m[10] = 1f;           // z pass-through
        m[12] = -1f;          // x translation
        m[13] = 1f;           // y translation
        m[15] = 1f;           // w
        return m;
    }

    /// <summary>
    /// Packs sprite vertices into a flat interleaved float buffer laid out as
    /// <c>[x, y, z, u, v, r, g, b, a]</c> per vertex (see
    /// <see cref="SpriteVertexFloatCount"/>). This is exactly what the GL backend
    /// uploads to the vertex buffer.
    /// </summary>
    public static float[] PackSpriteVertices(IReadOnlyList<SpriteVertex> vertices)
    {
        if (vertices is null) throw new ArgumentNullException(nameof(vertices));

        var data = new float[vertices.Count * SpriteVertexFloatCount];
        for (int i = 0; i < vertices.Count; i++)
        {
            SpriteVertex v = vertices[i];
            int o = i * SpriteVertexFloatCount;
            data[o + 0] = v.Position.X;
            data[o + 1] = v.Position.Y;
            data[o + 2] = v.Position.Z;
            data[o + 3] = v.Uv.X;
            data[o + 4] = v.Uv.Y;
            data[o + 5] = v.Color.X;
            data[o + 6] = v.Color.Y;
            data[o + 7] = v.Color.Z;
            data[o + 8] = v.Color.W;
        }
        return data;
    }

    /// <summary>
    /// Tessellates a circle into <paramref name="segments"/> points around
    /// <paramref name="center"/>, starting at angle 0 (positive X) and walking
    /// counter-clockwise (Y-up). Intended for rendering as a GL line loop.
    /// </summary>
    public static Vec2[] CircleOutline(Vec2 center, float radius, int segments)
    {
        if (segments < 3)
            throw new ArgumentOutOfRangeException(nameof(segments), "A circle needs at least 3 segments.");

        var points = new Vec2[segments];
        float step = 2f * System.MathF.PI / segments;
        for (int i = 0; i < segments; i++)
        {
            float angle = step * i;
            points[i] = new Vec2(
                center.X + radius * System.MathF.Cos(angle),
                center.Y + radius * System.MathF.Sin(angle));
        }
        return points;
    }
}