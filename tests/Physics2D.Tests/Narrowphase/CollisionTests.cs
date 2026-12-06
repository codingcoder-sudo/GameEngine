using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests.Narrowphase;

public class CollisionTests
{
    private static Transform T(Vec2 p, float a = 0f) => new(p, a);

    // --- circle vs circle ---

    [Fact]
    public void Overlapping_circles_produce_one_point_with_normal_and_penetration()
    {
        var a = new CircleShape(1f);
        var b = new CircleShape(1f);
        // centers 1.5 apart, radii sum 2 => penetration 0.5, normal A->B = +x
        bool hit = Collision.CollideCircles(a, T(Vec2.Zero), b, T(new Vec2(1.5f, 0)), out var m);

        Assert.True(hit);
        Assert.Equal(1, m.PointCount);
        Assert.Equal(1f, m.Normal.X, 4);
        Assert.Equal(0f, m.Normal.Y, 4);
        Assert.Equal(0.5f, m.Penetration0, 4);
        AssertVec.Equal(new Vec2(1, 0), m.Point0); // on A's surface toward B
    }

    [Fact]
    public void Separated_circles_do_not_collide()
    {
        var a = new CircleShape(1f);
        var b = new CircleShape(1f);
        Assert.False(Collision.CollideCircles(a, T(Vec2.Zero), b, T(new Vec2(3, 0)), out _));
    }

    [Fact]
    public void Touching_circles_collide_with_zero_penetration()
    {
        var a = new CircleShape(1f);
        var b = new CircleShape(1f);
        bool hit = Collision.CollideCircles(a, T(Vec2.Zero), b, T(new Vec2(2, 0)), out var m);
        Assert.True(hit);
        Assert.Equal(0f, m.Penetration0, 4);
    }

    [Fact]
    public void Coincident_circle_centers_use_a_fallback_normal()
    {
        var a = new CircleShape(1f);
        var b = new CircleShape(1f);
        bool hit = Collision.CollideCircles(a, T(Vec2.Zero), b, T(Vec2.Zero), out var m);
        Assert.True(hit);
        Assert.Equal(2f, m.Penetration0, 4); // fully overlapped: push out by rA + rB
        Assert.True(m.Normal.LengthSquared() > 0.9f);
    }

    // --- circle vs polygon (normal points polygon -> circle) ---

    [Fact]
    public void Circle_face_contact_reports_face_normal_and_penetration()
    {
        var circle = new CircleShape(1f);
        var box = BoxShape.Create(new Vec2(1, 1));
        // circle at origin r=1; box centered (1.5,0) => left face at x=0.5.
        // center-to-face distance 0.5 < r => penetration 0.5, normal polygon->circle = -x.
        bool hit = Collision.CollideCirclePolygon(circle, T(Vec2.Zero), box, T(new Vec2(1.5f, 0)), out var m);

        Assert.True(hit);
        Assert.Equal(1, m.PointCount);
        Assert.Equal(-1f, m.Normal.X, 4);
        Assert.Equal(0f, m.Normal.Y, 4);
        Assert.Equal(0.5f, m.Penetration0, 4);
        // contact point on the face, between the shapes
        Assert.Equal(0.5f, m.Point0.X, 3);
        Assert.Equal(0f, m.Point0.Y, 3);
    }

    [Fact]
    public void Circle_near_polygon_corner_uses_vertex_region_normal()
    {
        var circle = new CircleShape(0.5f);
        var box = BoxShape.Create(new Vec2(1, 1));
        // corner at (1,1); center (1.3,1.3) => distance ~0.424 < 0.5.
        // past the corner vertex => normal points from corner to center (diagonal).
        bool hit = Collision.CollideCirclePolygon(circle, T(new Vec2(1.3f, 1.3f)), box, T(Vec2.Zero), out var m);

        Assert.True(hit);
        Assert.Equal(1, m.PointCount);
        float inv = 1f / MathF.Sqrt(2f);
        Assert.Equal(inv, m.Normal.X, 3);
        Assert.Equal(inv, m.Normal.Y, 3);
        Assert.InRange(m.PointCount, 1, 2);
        Assert.True(m.Penetration0 > 0f);
        // penetration = r - dist(center, corner) = 0.5 - 0.3*sqrt(2) ~ 0.0757
        Assert.Equal(0.5f - 0.3f * MathF.Sqrt(2f), m.Penetration0, 3);
    }

    [Fact]
    public void Circle_misses_polygon_corner()
    {
        var circle = new CircleShape(0.5f);
        var box = BoxShape.Create(new Vec2(1, 1));
        // corner (1,1), center (1.6,1.6): distance ~0.849 > 0.5
        Assert.False(Collision.CollideCirclePolygon(circle, T(new Vec2(1.6f, 1.6f)), box, T(Vec2.Zero), out _));
    }

    [Fact]
    public void Circle_center_inside_polygon_still_reports_penetration()
    {
        var circle = new CircleShape(0.5f);
        var box = BoxShape.Create(new Vec2(2, 2));
        bool hit = Collision.CollideCirclePolygon(circle, T(Vec2.Zero), box, T(Vec2.Zero), out var m);
        Assert.True(hit);
        Assert.Equal(1, m.PointCount);
        Assert.True(m.Penetration0 > 0f);
    }

    // --- polygon vs polygon (SAT + face clipping) ---

    [Fact]
    public void Overlapping_boxes_produce_two_point_manifold()
    {
        var a = BoxShape.Create(new Vec2(1, 1));
        var b = BoxShape.Create(new Vec2(1, 1));
        // A spans x[-1,1], B centered (1.5,0) spans x[0.5,2.5] => overlap 0.5 on A's right face.
        bool hit = Collision.CollidePolygons(a, T(Vec2.Zero), b, T(new Vec2(1.5f, 0)), out var m);

        Assert.True(hit);
        Assert.Equal(2, m.PointCount);
        Assert.Equal(1f, m.Normal.X, 4); // A -> B
        Assert.Equal(0f, m.Normal.Y, 4);
        Assert.Equal(0.5f, m.Penetration0, 4);
        Assert.Equal(0.5f, m.Penetration1, 4);
        Assert.Equal(0.5f, m.Point0.X, 3);
        Assert.Equal(0.5f, m.Point1.X, 3);
        // points span the overlap region on the reference face (y = -1 and +1)
        var ys = new[] { m.Point0.Y, m.Point1.Y };
        Array.Sort(ys);
        Assert.Equal(-1f, ys[0], 3);
        Assert.Equal(1f, ys[1], 3);
    }

    [Fact]
    public void Separated_boxes_do_not_collide()
    {
        var a = BoxShape.Create(new Vec2(1, 1));
        var b = BoxShape.Create(new Vec2(1, 1));
        Assert.False(Collision.CollidePolygons(a, T(Vec2.Zero), b, T(new Vec2(3, 0)), out _));
    }

    [Fact]
    public void Normal_points_from_first_polygon_to_second_when_flipped()
    {
        var a = BoxShape.Create(new Vec2(1, 1));
        var b = BoxShape.Create(new Vec2(1, 1));
        // A on the right of B: A->B normal must be -x.
        bool hit = Collision.CollidePolygons(a, T(new Vec2(1.5f, 0)), b, T(Vec2.Zero), out var m);
        Assert.True(hit);
        Assert.Equal(-1f, m.Normal.X, 4);
        Assert.Equal(2, m.PointCount);
    }

    [Fact]
    public void Rotated_box_overlap_is_detected()
    {
        var a = BoxShape.Create(new Vec2(1, 1));
        var b = BoxShape.Create(new Vec2(1, 1));
        // diamond of B (rotated 45 deg) centered (2.2,0): left tip at x ~ 0.786 < 1 => overlap
        bool hit = Collision.CollidePolygons(a, T(Vec2.Zero), b, T(new Vec2(2.2f, 0), MathF.PI / 4), out var m);
        Assert.True(hit);
        Assert.InRange(m.PointCount, 1, 2);
        Assert.True(m.Penetration0 > 0f);
    }

    [Fact]
    public void Feature_ids_are_stable_across_identical_queries()
    {
        var a = BoxShape.Create(new Vec2(1, 1));
        var b = BoxShape.Create(new Vec2(1, 1));
        var tb = T(new Vec2(1.5f, 0.02f));

        Collision.CollidePolygons(a, T(Vec2.Zero), b, tb, out var m1);
        Collision.CollidePolygons(a, T(Vec2.Zero), b, tb, out var m2);

        Assert.Equal(m1.FeatureId0, m2.FeatureId0);
        Assert.Equal(m1.FeatureId1, m2.FeatureId1);
        Assert.Equal(2, m1.PointCount);
    }

    [Fact]
    public void Feature_ids_differ_between_the_two_points_of_a_face_contact()
    {
        var a = BoxShape.Create(new Vec2(1, 1));
        var b = BoxShape.Create(new Vec2(1, 1));
        Collision.CollidePolygons(a, T(Vec2.Zero), b, T(new Vec2(1.5f, 0)), out var m);
        Assert.NotEqual(m.FeatureId0, m.FeatureId1);
    }

    // --- fixture-level dispatch (Collide) ---

    [Fact]
    public void Collide_dispatches_and_keeps_normal_from_first_fixture_to_second()
    {
        var bodyA = new Body(BodyType.Static);
        bodyA.SetTransform(Vec2.Zero, 0f);
        bodyA.CreateFixture(new CircleShape(1f));

        var bodyB = new Body(BodyType.Static);
        bodyB.SetTransform(new Vec2(1.5f, 0), 0f);
        bodyB.CreateFixture(BoxShape.Create(new Vec2(1, 1)));

        bool hit = Collision.Collide(bodyA.Fixtures[0], bodyA, bodyB.Fixtures[0], bodyB, out var m);

        Assert.True(hit);
        Assert.Equal(1, m.PointCount);
        // circle (A) -> box (B): normal must point +x
        Assert.Equal(1f, m.Normal.X, 4);
        Assert.Equal(0.5f, m.Penetration0, 4);
    }

    [Fact]
    public void Collide_polygon_vs_circle_normal_points_polygon_to_circle()
    {
        var bodyA = new Body(BodyType.Static);
        bodyA.CreateFixture(BoxShape.Create(new Vec2(1, 1)));

        var bodyB = new Body(BodyType.Static);
        bodyB.SetTransform(new Vec2(1.5f, 0), 0f);
        bodyB.CreateFixture(new CircleShape(1f));

        bool hit = Collision.Collide(bodyA.Fixtures[0], bodyA, bodyB.Fixtures[0], bodyB, out var m);

        Assert.True(hit);
        // box (A) -> circle (B): normal +x
        Assert.Equal(1f, m.Normal.X, 4);
    }
}