using Physics2D.Math;
using Xunit;

namespace Physics2D.Tests.Math;

public class Vec2Tests
{
    // --- arithmetic ---

    [Fact]
    public void Add_components()
    {
        var r = new Vec2(1, 2) + new Vec2(3, 4);
        Assert.Equal(4, r.X, 10);
        Assert.Equal(6, r.Y, 10);
    }

    [Fact]
    public void Subtract_components()
    {
        var r = new Vec2(5, 3) - new Vec2(2, 7);
        Assert.Equal(3, r.X, 10);
        Assert.Equal(-4, r.Y, 10);
    }

    [Fact]
    public void Multiply_scalar_scales_both_components()
    {
        var r = new Vec2(2, 3) * 2;
        Assert.Equal(4, r.X, 10);
        Assert.Equal(6, r.Y, 10);
    }

    [Fact]
    public void Unary_negate_flips_signs()
    {
        var r = -new Vec2(2, -3);
        Assert.Equal(-2, r.X, 10);
        Assert.Equal(3, r.Y, 10);
    }

    // --- products ---

    [Fact]
    public void Dot_is_sum_of_component_products()
    {
        // 1*3 + 2*4 = 11
        Assert.Equal(11, Vec2.Dot(new Vec2(1, 2), new Vec2(3, 4)), 10);
    }

    [Fact]
    public void Cross_returns_scalar_z_of_3d_cross()
    {
        // 1*4 - 2*3 = -2
        Assert.Equal(-2, Vec2.Cross(new Vec2(1, 2), new Vec2(3, 4)), 10);
    }

    [Fact]
    public void Perp_rotates_90_degrees_counter_clockwise()
    {
        var p = new Vec2(1, 2).Perp();
        Assert.Equal(-2, p.X, 10);
        Assert.Equal(1, p.Y, 10);
    }

    // --- length ---

    [Fact]
    public void Length_of_3_4_is_5()
    {
        Assert.Equal(5, new Vec2(3, 4).Length(), 10);
    }

    [Fact]
    public void LengthSquared_skips_sqrt()
    {
        Assert.Equal(25, new Vec2(3, 4).LengthSquared(), 10);
    }

    [Fact]
    public void Normalize_returns_unit_vector()
    {
        var n = new Vec2(3, 4).Normalized();
        Assert.Equal(0.6, n.X, 5);
        Assert.Equal(0.8, n.Y, 5);
        Assert.Equal(1, n.Length(), 5);
    }

    [Fact]
    public void Normalize_of_zero_vector_returns_zero_without_nan()
    {
        var n = Vec2.Zero.Normalized();
        Assert.Equal(0, n.X, 10);
        Assert.Equal(0, n.Y, 10);
    }

    [Fact]
    public void Distance_between_points()
    {
        Assert.Equal(5, Vec2.Distance(new Vec2(0, 0), new Vec2(3, 4)), 10);
    }

    // --- rotation / reflection ---

    [Fact]
    public void Rotate_90_ccw_maps_x_axis_to_y_axis()
    {
        var r = new Vec2(1, 0).Rotated(MathF.PI / 2);
        Assert.Equal(0, r.X, 4);
        Assert.Equal(1, r.Y, 4);
    }

    [Fact]
    public void Rotate_preserves_length()
    {
        var v = new Vec2(3, 4);
        var r = v.Rotated(1.23f);
        Assert.Equal(v.Length(), r.Length(), 4);
    }

    [Fact]
    public void Reflect_bounces_off_vertical_wall()
    {
        // v=(1,-1), n=(0,1): v - 2(v.n)n = (1,1)
        var r = new Vec2(1, -1).Reflect(new Vec2(0, 1));
        Assert.Equal(1, r.X, 10);
        Assert.Equal(1, r.Y, 10);
    }

    // --- misc ---

    [Fact]
    public void Lerp_midpoint()
    {
        var r = Vec2.Lerp(new Vec2(0, 0), new Vec2(4, 6), 0.5f);
        Assert.Equal(2, r.X, 10);
        Assert.Equal(3, r.Y, 10);
    }

    [Fact]
    public void Min_and_max_componentwise()
    {
        var a = new Vec2(1, 5);
        var b = new Vec2(3, 2);
        Assert.Equal(new Vec2(1, 2), Vec2.Min(a, b));
        Assert.Equal(new Vec2(3, 5), Vec2.Max(a, b));
    }

    [Fact]
    public void Equality_compares_components()
    {
        Assert.Equal(new Vec2(1.5f, -2f), new Vec2(1.5f, -2f));
        Assert.NotEqual(new Vec2(1.5f, -2f), new Vec2(1.5f, -2.0001f));
    }

    [Fact]
    public void Constants_are_zero_and_unit()
    {
        Assert.Equal(0, Vec2.Zero.X, 10);
        Assert.Equal(0, Vec2.Zero.Y, 10);
        Assert.Equal(1, Vec2.UnitX.X, 10);
        Assert.Equal(0, Vec2.UnitX.Y, 10);
    }
}