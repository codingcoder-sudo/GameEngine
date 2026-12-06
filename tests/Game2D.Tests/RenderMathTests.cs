using Game2D;
using Physics2D.Math;
using Xunit;

namespace Game2D.Tests;

/// <summary>
/// Pure render math consumed by the M4c GL backend: the screen-&gt;clip
/// orthographic projection, sprite vertex packing, and circle tessellation.
/// No GL — everything here is deterministic float math.
/// </summary>
public class RenderMathTests
{
    // Applies a column-major 4x4 matrix (OpenGL layout) to a point and returns
    // the resulting clip-space vector (x, y, z, w).
    private static (float X, float Y, float Z, float W) Transform(float[] m, float x, float y, float z = 0f) =>
        (
            m[0] * x + m[4] * y + m[8] * z + m[12],
            m[1] * x + m[5] * y + m[9] * z + m[13],
            m[2] * x + m[6] * y + m[10] * z + m[14],
            m[3] * x + m[7] * y + m[11] * z + m[15]
        );

    // --- Screen -> clip orthographic projection ---

    [Fact]
    public void ScreenToClip_returns_a_16_float_matrix()
    {
        var m = RenderMath.ScreenToClipOrtho(1280, 720);
        Assert.Equal(16, m.Length);
    }

    [Fact]
    public void ScreenToClip_maps_top_left_to_ndc_minus_one_plus_one()
    {
        var m = RenderMath.ScreenToClipOrtho(1280, 720);
        var clip = Transform(m, 0f, 0f);
        Assert.Equal(-1f, clip.X, 4);
        Assert.Equal(+1f, clip.Y, 4); // Y-down screen top -> Y-up clip top
        Assert.Equal(1f, clip.W, 4);
    }

    [Fact]
    public void ScreenToClip_maps_bottom_right_to_ndc_plus_one_minus_one()
    {
        var m = RenderMath.ScreenToClipOrtho(1280, 720);
        var clip = Transform(m, 1280f, 720f);
        Assert.Equal(+1f, clip.X, 4);
        Assert.Equal(-1f, clip.Y, 4);
        Assert.Equal(1f, clip.W, 4);
    }

    [Fact]
    public void ScreenToClip_maps_the_other_two_corners()
    {
        var m = RenderMath.ScreenToClipOrtho(800, 600);
        var tr = Transform(m, 800f, 0f); // top-right
        var bl = Transform(m, 0f, 600f); // bottom-left
        Assert.Equal(+1f, tr.X, 4);
        Assert.Equal(+1f, tr.Y, 4);
        Assert.Equal(-1f, bl.X, 4);
        Assert.Equal(-1f, bl.Y, 4);
    }

    [Fact]
    public void ScreenToClip_maps_the_center_to_the_origin()
    {
        var m = RenderMath.ScreenToClipOrtho(1280, 720);
        var clip = Transform(m, 640f, 360f);
        Assert.Equal(0f, clip.X, 4);
        Assert.Equal(0f, clip.Y, 4);
    }

    [Fact]
    public void ScreenToClip_passes_depth_through()
    {
        var m = RenderMath.ScreenToClipOrtho(1280, 720);
        var clip = Transform(m, 100f, 100f, z: 0.5f);
        Assert.Equal(0.5f, clip.Z, 4);
    }

    // --- Sprite vertex packing ---

    [Fact]
    public void PackSpriteVertices_emits_nine_floats_per_vertex()
    {
        var vertices = new[]
        {
            SpriteVertex.At(new Vec2(1f, 2f), new Vec2(0.25f, 0.5f), new System.Numerics.Vector4(1f, 0f, 0f, 1f)),
            SpriteVertex.At(new Vec2(3f, 4f), new Vec2(0.75f, 1f), new System.Numerics.Vector4(0f, 1f, 0f, 0.5f)),
        };

        var data = RenderMath.PackSpriteVertices(vertices);

        Assert.Equal(2 * 9, data.Length);
    }

    [Fact]
    public void PackSpriteVertices_lays_out_x_y_z_u_v_r_g_b_a()
    {
        var v = new SpriteVertex(
            new Vec3(10f, 20f, 0.5f),
            new Vec2(0.25f, 0.75f),
            new System.Numerics.Vector4(0.1f, 0.2f, 0.3f, 0.4f));

        var data = RenderMath.PackSpriteVertices(new[] { v });

        Assert.Equal(9, data.Length);
        Assert.Equal(10f, data[0], 5); // x
        Assert.Equal(20f, data[1], 5); // y
        Assert.Equal(0.5f, data[2], 5); // z (depth)
        Assert.Equal(0.25f, data[3], 5); // u
        Assert.Equal(0.75f, data[4], 5); // v
        Assert.Equal(0.1f, data[5], 5); // r
        Assert.Equal(0.2f, data[6], 5); // g
        Assert.Equal(0.3f, data[7], 5); // b
        Assert.Equal(0.4f, data[8], 5); // a
    }

    [Fact]
    public void PackSpriteVertices_of_an_empty_list_is_empty()
    {
        Assert.Empty(RenderMath.PackSpriteVertices(System.Array.Empty<SpriteVertex>()));
    }

    // --- Circle tessellation (debug draw) ---

    [Fact]
    public void CircleOutline_returns_the_requested_number_of_points()
    {
        var pts = RenderMath.CircleOutline(Vec2.Zero, 1f, 16);
        Assert.Equal(16, pts.Length);
    }

    [Fact]
    public void CircleOutline_starts_at_angle_zero_and_walks_counter_clockwise()
    {
        var pts = RenderMath.CircleOutline(Vec2.Zero, 2f, 8);

        // Angle 0 -> (center.x + r, center.y)
        Assert.Equal(2f, pts[0].X, 4);
        Assert.Equal(0f, pts[0].Y, 4);

        // 90 degrees (a quarter of the way around) -> (center.x, center.y + r)
        Assert.Equal(0f, pts[2].X, 4);
        Assert.Equal(2f, pts[2].Y, 4);
    }

    [Fact]
    public void CircleOutline_points_all_lie_on_the_radius()
    {
        var center = new Vec2(5f, -3f);
        var pts = RenderMath.CircleOutline(center, 1.5f, 24);

        foreach (var p in pts)
        {
            float dx = p.X - center.X;
            float dy = p.Y - center.Y;
            float dist = System.MathF.Sqrt(dx * dx + dy * dy);
            Assert.InRange(dist, 1.5f - 1e-4f, 1.5f + 1e-4f);
        }
    }

    [Fact]
    public void CircleOutline_honors_the_center_offset()
    {
        var center = new Vec2(10f, 10f);
        var pts = RenderMath.CircleOutline(center, 1f, 4);
        Assert.Equal(11f, pts[0].X, 4);
        Assert.Equal(10f, pts[0].Y, 4);
    }

    [Fact]
    public void CircleOutline_rejects_too_few_segments()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderMath.CircleOutline(Vec2.Zero, 1f, 2));
    }
}