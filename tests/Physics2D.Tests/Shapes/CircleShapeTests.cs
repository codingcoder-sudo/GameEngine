using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests.Shapes;

public class CircleShapeTests
{
    [Fact]
    public void Radius_is_stored()
    {
        Assert.Equal(2, new CircleShape(2f).Radius, 5);
    }

    [Fact]
    public void Mass_data_for_unit_density()
    {
        var md = new CircleShape(2f).ComputeMass(1f);
        Assert.Equal(MathF.PI * 4, md.Mass, 4);        // density * pi * r^2
        Assert.Equal(8 * MathF.PI, md.Inertia, 4);     // 0.5 * m * r^2
        Assert.Equal(Vec2.Zero, md.Center);
    }

    [Fact]
    public void Zero_radius_throws()
    {
        Assert.Throws<System.ArgumentException>(() => new CircleShape(0));
    }

    [Fact]
    public void ContainsPoint_is_exact_and_boundary_inclusive()
    {
        var circle = new CircleShape(1f);
        Assert.True(circle.ContainsPoint(Vec2.Zero));
        Assert.True(circle.ContainsPoint(new Vec2(0.5f, 0.5f))); // length ~0.707 < 1
        Assert.True(circle.ContainsPoint(new Vec2(1f, 0f)));     // exactly on the rim
        Assert.False(circle.ContainsPoint(new Vec2(1.001f, 0f)));
    }
}

public class BoxShapeTests
{
    [Fact]
    public void Box_from_half_extents_is_centered_square_or_rectangle()
    {
        var box = BoxShape.Create(new Vec2(1, 2));
        Assert.Equal(8, box.Area, 4);                  // (2*1) * (2*2)

        var md = box.ComputeMass(1f);
        Assert.Equal(8, md.Mass, 4);
        Assert.Equal(4, box.Vertices.Count);
        foreach (var v in box.Vertices)
        {
            Assert.True(MathF.Abs(MathF.Abs(v.X) - 1f) < 1e-4f, $"vertex X {v.X} not ±1");
            Assert.True(MathF.Abs(MathF.Abs(v.Y) - 2f) < 1e-4f, $"vertex Y {v.Y} not ±2");
        }
    }

    [Fact]
    public void ContainsPoint_is_exact_and_boundary_inclusive()
    {
        var box = BoxShape.Create(new Vec2(1f, 2f));
        Assert.True(box.ContainsPoint(Vec2.Zero));
        Assert.True(box.ContainsPoint(new Vec2(0.9f, 1.9f)));
        Assert.True(box.ContainsPoint(new Vec2(1f, 0f)));       // exactly on the face
        Assert.False(box.ContainsPoint(new Vec2(1.001f, 0f)));
        Assert.False(box.ContainsPoint(new Vec2(0f, 2.5f)));
    }
}