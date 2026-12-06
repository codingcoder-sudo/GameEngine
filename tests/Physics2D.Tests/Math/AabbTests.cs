using Physics2D.Math;
using Xunit;

namespace Physics2D.Tests.Math;

public class AabbTests
{
    [Fact]
    public void Overlaps_detects_intersection()
    {
        var a = new Aabb(new Vec2(0, 0), new Vec2(2, 2));
        var b = new Aabb(new Vec2(1, 1), new Vec2(3, 3));
        var c = new Aabb(new Vec2(2.001f, 0), new Vec2(4, 2));
        Assert.True(a.Overlaps(b));
        Assert.True(b.Overlaps(a));
        Assert.False(a.Overlaps(c));
    }

    [Fact]
    public void Overlaps_touching_edges_count_as_overlap()
    {
        var a = new Aabb(new Vec2(0, 0), new Vec2(2, 2));
        var b = new Aabb(new Vec2(2, 0), new Vec2(4, 2));
        Assert.True(a.Overlaps(b));
    }

    [Fact]
    public void Contains_point_inside_and_outside()
    {
        var a = new Aabb(new Vec2(-1, -1), new Vec2(1, 1));
        Assert.True(a.Contains(Vec2.Zero));
        Assert.True(a.Contains(new Vec2(1, 1)));   // boundary inclusive
        Assert.False(a.Contains(new Vec2(1.0001f, 0)));
        Assert.False(a.Contains(new Vec2(-2, 0)));
    }

    [Fact]
    public void Contains_other_aabb()
    {
        var outer = new Aabb(new Vec2(-2, -2), new Vec2(2, 2));
        var inner = new Aabb(new Vec2(-1, -1), new Vec2(1, 1));
        Assert.True(outer.Contains(inner));
        Assert.False(inner.Contains(outer));
    }

    [Fact]
    public void From_center_and_half_extents()
    {
        var a = Aabb.FromCenterAndExtents(new Vec2(5, 5), new Vec2(1, 2));
        Assert.Equal(new Vec2(4, 3), a.Min);
        Assert.Equal(new Vec2(6, 7), a.Max);
    }

    [Fact]
    public void Constructor_normalizes_inverted_corners()
    {
        var a = new Aabb(new Vec2(2, 2), new Vec2(0, 0));
        Assert.Equal(new Vec2(0, 0), a.Min);
        Assert.Equal(new Vec2(2, 2), a.Max);
    }

    [Fact]
    public void Expanded_grows_margin_in_all_directions()
    {
        var a = new Aabb(new Vec2(0, 0), new Vec2(2, 2)).Expanded(0.5f);
        Assert.Equal(new Vec2(-0.5f, -0.5f), a.Min);
        Assert.Equal(new Vec2(2.5f, 2.5f), a.Max);
    }

    [Fact]
    public void Enclose_covers_both_boxes()
    {
        var a = new Aabb(new Vec2(0, 0), new Vec2(1, 1));
        var b = new Aabb(new Vec2(-3, 2), new Vec2(0.5f, 3));
        var u = a.Enclose(b);
        Assert.Equal(new Vec2(-3, 0), u.Min);
        Assert.Equal(new Vec2(1, 3), u.Max);
    }

    [Fact]
    public void Center_and_size()
    {
        var a = new Aabb(new Vec2(0, 0), new Vec2(4, 2));
        Assert.Equal(new Vec2(2, 1), a.Center());
        Assert.Equal(new Vec2(4, 2), a.Size());
    }
}