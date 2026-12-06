using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests.Shapes;

public class PolygonShapeTests
{
    private static readonly Vec2[] Square = { new(0, 0), new(2, 0), new(2, 2), new(0, 2) };

    /// <summary>Independent shoelace signed area — used to assert winding, not derived from production code.</summary>
    private static float SignedArea(System.Collections.Generic.IReadOnlyList<Vec2> v)
    {
        float sum = 0;
        for (int i = 0; i < v.Count; i++)
        {
            Vec2 a = v[i], b = v[(i + 1) % v.Count];
            sum += a.X * b.Y - b.X * a.Y;
        }
        return sum * 0.5f;
    }

    [Fact]
    public void Square_area_and_mass_data()
    {
        var poly = new PolygonShape(Square);
        Assert.Equal(4, poly.Area, 4);

        var md = poly.ComputeMass(1f);
        Assert.Equal(4, md.Mass, 4);                       // density * area
        Assert.Equal(8f / 3f, md.Inertia, 4);              // m*(w^2+h^2)/12 about centroid
        Assert.Equal(Vec2.Zero, md.Center);                // vertices stored centroid-relative
    }

    [Fact]
    public void Vertices_are_stored_relative_to_centroid()
    {
        var poly = new PolygonShape(Square);
        Assert.Equal(4, poly.Vertices.Count);
        foreach (var v in poly.Vertices)
            Assert.Equal(2, v.LengthSquared(), 3);         // all corners at distance sqrt(2) from centroid
        // centroid of stored vertices ~ origin
        Vec2 c = Vec2.Zero;
        foreach (var v in poly.Vertices) c += v;
        c *= 1f / poly.Vertices.Count;
        Assert.True(c.LengthSquared() < 1e-5f, $"centroid {c} is not at the origin");
    }

    [Fact]
    public void Clockwise_input_is_normalized_to_counter_clockwise()
    {
        Vec2[] cw = { new(0, 0), new(0, 2), new(2, 2), new(2, 0) };
        var poly = new PolygonShape(cw);
        Assert.True(SignedArea(poly.Vertices) > 0);
        Assert.Equal(4, poly.Area, 4);
    }

    [Fact]
    public void Triangle_mass_data()
    {
        Vec2[] tri = { new(0, 0), new(2, 0), new(0, 2) };
        var poly = new PolygonShape(tri);
        Assert.Equal(2, poly.Area, 4);

        var md = poly.ComputeMass(1f);
        Assert.Equal(2, md.Mass, 4);
        Assert.Equal(8f / 9f, md.Inertia, 4);              // m*(a^2+b^2)/18 for right triangle legs 2
    }

    [Fact]
    public void Collinear_and_duplicate_vertices_are_removed()
    {
        Vec2[] input = { new(0, 0), new(1, 0), new(2, 0), new(2, 2), new(0, 2), new(0, 0) };
        var poly = new PolygonShape(input);
        Assert.Equal(4, poly.Vertices.Count);
        Assert.Equal(4, poly.Area, 4);
    }

    [Fact]
    public void Non_convex_input_throws()
    {
        Vec2[] reflex = { new(0, 0), new(2, 0), new(2, 2), new(1, 1), new(0, 2) };
        Assert.Throws<System.ArgumentException>(() => new PolygonShape(reflex));
    }

    [Fact]
    public void Fewer_than_three_vertices_throws()
    {
        Assert.Throws<System.ArgumentException>(() => new PolygonShape(new[] { new Vec2(0, 0), new Vec2(1, 1) }));
    }

    [Fact]
    public void Support_returns_vertex_maximizing_dot_with_direction()
    {
        var poly = new PolygonShape(new[] { new Vec2(-1, -1), new Vec2(1, -1), new Vec2(1, 1), new Vec2(-1, 1) });
        Vec2 dir = new(1, 0.5f);
        Vec2 support = poly.GetSupport(dir);

        float best = float.NegativeInfinity;
        foreach (var v in poly.Vertices) best = MathF.Max(best, Vec2.Dot(v, dir));
        Assert.Equal(best, Vec2.Dot(support, dir), 4);
    }

    [Fact]
    public void ContainsPoint_is_exact_and_boundary_inclusive()
    {
        // CCW right triangle; the constructor recenters vertices on the centroid.
        var tri = new PolygonShape(new[] { new Vec2(0, 0), new Vec2(2, 0), new Vec2(0, 2) });

        Assert.True(tri.ContainsPoint(Vec2.Zero)); // centroid

        // Midpoints of edges lie exactly on the boundary: inside.
        Vec2 edgeMid = (tri.Vertices[0] + tri.Vertices[1]) * 0.5f;
        Assert.True(tri.ContainsPoint(edgeMid));

        // Scaling a boundary point away from the centroid exits a convex shape.
        Assert.False(tri.ContainsPoint(edgeMid * 1.05f));
        Assert.False(tri.ContainsPoint(new Vec2(5, 5)));
    }
}