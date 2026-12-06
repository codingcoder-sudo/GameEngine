using Physics2D.Math;
using Xunit;

namespace Physics2D.Tests.Math;

public class Mat22Tests
{
    [Fact]
    public void Identity_leaves_vectors_unchanged()
    {
        var v = new Vec2(3, -4);
        Assert.Equal(v, Mat22.Identity.Mul(v));
    }

    [Fact]
    public void FromAngle_90_deg_maps_x_axis_to_y_axis()
    {
        var r = Mat22.FromAngle(MathF.PI / 2);
        var v = r.Mul(new Vec2(1, 0));
        Assert.Equal(0, v.X, 4);
        Assert.Equal(1, v.Y, 4);
    }

    [Fact]
    public void FromAngle_90_deg_maps_y_axis_to_negative_x_axis()
    {
        var r = Mat22.FromAngle(MathF.PI / 2);
        var v = r.Mul(new Vec2(0, 1));
        Assert.Equal(-1, v.X, 4);
        Assert.Equal(0, v.Y, 4);
    }

    [Fact]
    public void Mul_composes_two_rotations()
    {
        float a = 0.7f, b = -1.3f;
        var composed = Mat22.FromAngle(a) * Mat22.FromAngle(b);
        var v = new Vec2(2, 5);
        var expected = Mat22.FromAngle(a).Mul(Mat22.FromAngle(b).Mul(v));
        AssertVec.Equal(expected, composed.Mul(v));
    }

    [Fact]
    public void Transpose_undoes_rotation()
    {
        float a = 1.1f;
        var r = Mat22.FromAngle(a);
        var v = new Vec2(3, 4);
        AssertVec.Equal(v, r.Transpose().Mul(r.Mul(v)));
        // transpose of R(a) acts like R(-a)
        AssertVec.Equal(Mat22.FromAngle(-a).Mul(v), r.Transpose().Mul(v));
    }

    [Fact]
    public void Determinant_of_rotation_is_one()
    {
        Assert.Equal(1, Mat22.FromAngle(0.3f).Det(), 4);
        Assert.Equal(1, Mat22.Identity.Det(), 4);
    }
}