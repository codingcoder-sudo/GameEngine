using Physics2D.Math;
using Xunit;

namespace Physics2D.Tests.Math;

public class TransformTests
{
    [Fact]
    public void Identity_transforms_nothing()
    {
        var t = Transform.Identity;
        var v = new Vec2(3, -4);
        Assert.Equal(v, t.ToWorld(v));
        Assert.Equal(v, t.ToLocal(v));
    }

    [Fact]
    public void ToWorld_applies_position_then_rotation()
    {
        var t = new Transform(new Vec2(5, 5), 0);
        Assert.Equal(new Vec2(6, 7), t.ToWorld(new Vec2(1, 2)));
    }

    [Fact]
    public void ToWorld_rotates_around_position()
    {
        var t = new Transform(Vec2.Zero, MathF.PI / 2);
        var w = t.ToWorld(new Vec2(1, 0));
        Assert.Equal(0, w.X, 4);
        Assert.Equal(1, w.Y, 4);
    }

    [Fact]
    public void ToLocal_inverts_ToWorld()
    {
        var t = new Transform(new Vec2(3, -2), 0.9f);
        var v = new Vec2(1.5f, -0.5f);
        AssertVec.Equal(v, t.ToLocal(t.ToWorld(v)));
    }

    [Fact]
    public void ToLocal_subtracts_position()
    {
        var t = new Transform(new Vec2(5, 5), 0);
        Assert.Equal(new Vec2(1, 2), t.ToLocal(new Vec2(6, 7)));
    }
}