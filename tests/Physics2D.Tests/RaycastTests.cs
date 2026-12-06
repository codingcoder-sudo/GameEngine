using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

/// <summary>
/// Raycast query tests: shape-level casts (box/circle/polygon) and the world
/// closest-hit/all-hits queries with filtering.
/// </summary>
public class RaycastTests
{
    private static Body MakeBox(World world, Vec2 position, Vec2 halfExtents,
        FixtureDef? def = null, float angle = 0f)
    {
        var body = world.CreateBody(BodyType.Static);
        body.SetTransform(position, angle);
        body.CreateFixture(BoxShape.Create(halfExtents), def ?? new FixtureDef());
        return body;
    }

    // --- Shape-level casts ---

    [Fact]
    public void BoxRayCast_finds_entry_hit_and_rejects_inside_origins()
    {
        // Box at (0,0), half extents (1,1); ray travels along +X at y=0.
        // A 4-long segment from x=-3 reaches x=1, entering at x=-1 (fraction 0.5).
        var box = BoxShape.Create(new Vec2(1, 1));

        Assert.True(box.RayCast(new Vec2(-3, 0), new Vec2(4, 0), out var frac, out var normal));
        Assert.Equal(0.5f, frac, 4);
        AssertVec.Equal(new Vec2(-1, 0), new Vec2(-3, 0) + new Vec2(4, 0) * frac, 4);
        AssertVec.Equal(new Vec2(-1, 0), normal, 4); // front face normal opposes the ray

        // Ray starting inside the box hits nothing (Box2D-lite semantics).
        Assert.False(box.RayCast(Vec2.Zero, new Vec2(1, 0), out _, out _));
    }

    [Fact]
    public void BoxRayCast_misses_when_raying_away()
    {
        var box = BoxShape.Create(new Vec2(1, 1));
        Assert.False(box.RayCast(new Vec2(3, 0), new Vec2(1, 0), out _, out _));
        Assert.False(box.RayCast(new Vec2(-3, 5), new Vec2(1, 0), out _, out _));
    }

    [Fact]
    public void BoxRayCast_respects_segment_length()
    {
        var box = BoxShape.Create(new Vec2(1, 1));
        // Box front face is at x = -1; a 1.5-long ray from x=-3 reaches x=-1.5 only.
        Assert.False(box.RayCast(new Vec2(-3, 0), new Vec2(1.5f, 0), out _, out _));
    }

    [Fact]
    public void BoxRayCast_normal_is_per_face_not_corner()
    {
        // Ray aimed at the top-right corner region: entering through the top face
        // gives normal (0,1) even though the hit is near a corner.
        var box = BoxShape.Create(new Vec2(1, 1));
        Assert.True(box.RayCast(new Vec2(0.5f, 3), new Vec2(0, -4), out var frac, out var normal));
        Assert.Equal(0.5f, frac, 4); // enters at y = 1
        AssertVec.Equal(new Vec2(0, 1), normal, 4);
    }

    [Fact]
    public void CircleRayCast_finds_entry_point()
    {
        var circle = new CircleShape(1f);

        Assert.True(circle.RayCast(new Vec2(-3, 0), new Vec2(4, 0), out var frac, out var normal));
        Assert.Equal(0.5f, frac, 4); // enters at x = -1
        AssertVec.Equal(new Vec2(-1, 0), normal, 3); // normalized (-1,0)

        // Ray missing the circle entirely (offset above it).
        Assert.False(circle.RayCast(new Vec2(-3, 1.5f), new Vec2(4, 0), out _, out _));

        // Ray starting inside: no hit.
        Assert.False(circle.RayCast(Vec2.Zero, new Vec2(1, 0), out _, out _));
    }

    [Fact]
    public void PolygonRayCast_finds_face_hit_on_convex_polygon()
    {
        // Diamond (square rotated 45 degrees) centered at the origin.
        var diamond = new PolygonShape(new[]
        {
            new Vec2(1, 0), new Vec2(0, 1), new Vec2(-1, 0), new Vec2(0, -1),
        });

        // A ray straight down at x = 0.5 crosses the upper-right face (line x+y=1)
        // at (0.5, 0.5); the outward normal there is (1,1)/sqrt(2). The 5-long
        // segment reaches it at t = 2.5, i.e. fraction 0.5.
        Assert.True(diamond.RayCast(new Vec2(0.5f, 3), new Vec2(0, -5), out var frac, out var normal));
        Assert.Equal(0.5f, frac, 3);
        AssertVec.Equal(new Vec2(0.5f, 0.5f), new Vec2(0.5f, 3) + new Vec2(0, -5) * frac, 3);
        float invSqrt2 = MathF.Sqrt(0.5f);
        AssertVec.Equal(new Vec2(invSqrt2, invSqrt2), normal, 3);
    }

    [Fact]
    public void PolygonRayCast_transforms_ray_into_local_space()
    {
        // A 2 x 1 rectangle. Rotated 90 degrees it becomes 1 wide, 2 tall.
        var rect = new PolygonShape(new[]
        {
            new Vec2(-1, -0.5f), new Vec2(1, -0.5f), new Vec2(1, 0.5f), new Vec2(-1, 0.5f),
        });
        var transform = new Transform(Vec2.Zero, MathF.PI / 2f);

        // World ray straight down through the origin hits the rotated rectangle's
        // top edge at world (0, 1) with world normal (0, 1). The 3-long segment
        // reaches it at t = 2, i.e. fraction 2/3.
        Assert.True(rect.RayCast(new Vec2(0, 3), new Vec2(0, -3), transform, out var frac, out var normal));
        Assert.Equal(2f / 3f, frac, 3);
        AssertVec.Equal(new Vec2(0, 1), new Vec2(0, 3) + new Vec2(0, -3) * frac, 3);
        AssertVec.Equal(new Vec2(0, 1), normal, 3);
    }

    [Fact]
    public void PolygonRayCast_misses_when_raying_away()
    {
        var poly = new PolygonShape(new[]
        {
            new Vec2(-1, -1), new Vec2(1, -1), new Vec2(1, 1), new Vec2(-1, 1),
        });
        Assert.False(poly.RayCast(new Vec2(3, 0), new Vec2(1, 0), out _, out _));
    }

    // --- World queries ---

    [Fact]
    public void WorldRayCast_returns_closest_hit()
    {
        var world = new World { Gravity = Vec2.Zero };
        MakeBox(world, new Vec2(10, 0), new Vec2(1, 2));
        MakeBox(world, new Vec2(4, 0), new Vec2(1, 2));

        var ray = new Vec2(0, 0);
        var direction = new Vec2(4, 0); // reaches x = 4

        Assert.True(world.Raycast(ray, direction, out var hit));
        Assert.Equal(4, hit.Fixture.Body.Position.X, 4);
        Assert.Equal(0.75f, hit.Fraction, 4); // enters at x = 3
        AssertVec.Equal(new Vec2(3, 0), hit.Point, 4);
        AssertVec.Equal(new Vec2(-1, 0), hit.Normal, 3);

        // Ray that misses everything.
        Assert.False(world.Raycast(new Vec2(0, 50), new Vec2(4, 0), out _));
    }

    [Fact]
    public void WorldRayCast_hit_carries_fixture_and_user_data()
    {
        var world = new World { Gravity = Vec2.Zero };
        var body = world.CreateBody(BodyType.Static);
        body.SetTransform(Vec2.Zero, 0f);
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1)), new FixtureDef { UserData = "wall" });

        Assert.True(world.Raycast(new Vec2(-3, 0), new Vec2(4, 0), out var hit));
        Assert.Same(body, hit.Fixture.Body);
        Assert.Equal("wall", hit.Fixture.UserData);
    }

    [Fact]
    public void WorldRayCast_all_hits_reports_every_body_along_the_ray()
    {
        var world = new World { Gravity = Vec2.Zero };
        MakeBox(world, new Vec2(4, 0), new Vec2(1, 2));
        MakeBox(world, new Vec2(10, 0), new Vec2(1, 2));
        MakeBox(world, new Vec2(4, 20), new Vec2(1, 2)); // off the ray path

        var hits = world.RaycastAll(new Vec2(0, 0), new Vec2(10, 0), maxHits: 8);

        Assert.Equal(2, hits.Count);
        Assert.Equal(4, hits[0].Fixture.Body.Position.X, 4);
        Assert.Equal(10, hits[1].Fixture.Body.Position.X, 4);
    }

    [Fact]
    public void WorldRayCast_filter_can_exclude_bodies()
    {
        var world = new World { Gravity = Vec2.Zero };
        var ghost = MakeBox(world, new Vec2(4, 0), new Vec2(1, 2));
        var wall = MakeBox(world, new Vec2(10, 0), new Vec2(1, 2));

        var hits = world.RaycastAll(
            new Vec2(0, 0), new Vec2(10, 0), maxHits: 8,
            shouldHit: f => f.Body != ghost);

        Assert.Single(hits);
        Assert.Equal(wall.Id, hits[0].Fixture.Body.Id);

        // A filter rejecting everything yields no hits.
        Assert.False(world.Raycast(new Vec2(0, 0), new Vec2(10, 0), out _, _ => false));
    }

    [Fact]
    public void WorldRayCast_skips_sensors()
    {
        var world = new World { Gravity = Vec2.Zero };
        MakeBox(world, new Vec2(4, 0), new Vec2(1, 2), new FixtureDef { IsSensor = true });
        var solid = MakeBox(world, new Vec2(10, 0), new Vec2(1, 2));

        Assert.True(world.Raycast(new Vec2(0, 0), new Vec2(10, 0), out var hit));
        Assert.Equal(solid.Id, hit.Fixture.Body.Id);

        var hits = world.RaycastAll(new Vec2(0, 0), new Vec2(10, 0), maxHits: 8);
        Assert.Single(hits);
    }

    [Fact]
    public void WorldRayCast_skips_disabled_bodies()
    {
        var world = new World { Gravity = Vec2.Zero };
        var ghost = MakeBox(world, new Vec2(4, 0), new Vec2(1, 2));
        ghost.Enabled = false;
        var wall = MakeBox(world, new Vec2(10, 0), new Vec2(1, 2));

        Assert.True(world.Raycast(new Vec2(0, 0), new Vec2(10, 0), out var hit));
        Assert.Equal(wall.Id, hit.Fixture.Body.Id);
    }
}