using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

/// <summary>
/// World queries: AABB overlap and exact point containment. Queries report
/// enabled fixtures including sensors (they drive triggers/pickups); disabled
/// bodies are skipped. Results come in body creation order.
/// </summary>
public class QueryTests
{
    private static Body MakeBox(World world, Vec2 position, BodyType type = BodyType.Dynamic,
        float angle = 0f, FixtureDef? def = null)
    {
        var body = world.CreateBody(type);
        body.SetTransform(position, angle);
        body.CreateFixture(BoxShape.Create(new Vec2(0.5f, 0.5f)), def);
        return body;
    }

    // --- QueryAabb ---

    [Fact]
    public void QueryAabb_returns_fixtures_overlapping_the_area()
    {
        var world = new World();
        var inside = MakeBox(world, Vec2.Zero);          // spans [-0.5, 0.5]^2
        var outside = MakeBox(world, new Vec2(10, 0));

        var hits = world.QueryAabb(new Aabb(new Vec2(-1, -1), new Vec2(1, 1)));

        Assert.Contains(inside.Fixtures[0], hits);
        Assert.DoesNotContain(outside.Fixtures[0], hits);
    }

    [Fact]
    public void QueryAabb_includes_sensor_fixtures()
    {
        var world = new World();
        var sensor = MakeBox(world, Vec2.Zero, def: new FixtureDef { IsSensor = true });

        var hits = world.QueryAabb(new Aabb(new Vec2(-1, -1), new Vec2(1, 1)));

        Assert.Contains(sensor.Fixtures[0], hits);
    }

    [Fact]
    public void QueryAabb_skips_disabled_bodies()
    {
        var world = new World();
        var body = MakeBox(world, Vec2.Zero);
        body.Enabled = false;

        Assert.Empty(world.QueryAabb(new Aabb(new Vec2(-1, -1), new Vec2(1, 1))));
    }

    [Fact]
    public void QueryAabb_applies_shouldHit_filter()
    {
        var world = new World();
        var coin = MakeBox(world, Vec2.Zero, def: new FixtureDef { UserData = "coin" });
        var rock = MakeBox(world, new Vec2(0.2f, 0), def: new FixtureDef { UserData = "rock" });

        var hits = world.QueryAabb(
            new Aabb(new Vec2(-1, -1), new Vec2(1, 1)),
            shouldHit: f => (f.UserData as string) == "coin");

        Assert.Contains(coin.Fixtures[0], hits);
        Assert.DoesNotContain(rock.Fixtures[0], hits);
    }

    [Fact]
    public void QueryAabb_returns_empty_when_nothing_overlaps()
    {
        var world = new World();
        MakeBox(world, new Vec2(10, 10));

        Assert.Empty(world.QueryAabb(new Aabb(new Vec2(-1, -1), new Vec2(1, 1))));
    }

    // --- QueryPoint ---

    [Fact]
    public void QueryPoint_finds_the_box_containing_the_point()
    {
        var world = new World();
        MakeBox(world, new Vec2(2, 1)); // spans [1.5, 2.5] x [0.5, 1.5]

        Assert.Single(world.QueryPoint(new Vec2(2, 1)));
        Assert.Single(world.QueryPoint(new Vec2(1.5f, 0.5f))); // boundary inclusive
        Assert.Empty(world.QueryPoint(new Vec2(3, 1)));
        Assert.Empty(world.QueryPoint(Vec2.Zero));
    }

    [Fact]
    public void QueryPoint_respects_body_rotation()
    {
        var world = new World();
        // Unit square rotated 45 degrees: its corners reach +/-0.707 on the axes.
        MakeBox(world, Vec2.Zero, angle: MathF.PI / 4f);

        // (0.6, 0) is outside the axis-aligned square (0.6 > 0.5) but inside
        // the rotated one (local coords ~0.424, within the half-extents).
        Assert.Single(world.QueryPoint(new Vec2(0.6f, 0)));
    }

    [Fact]
    public void QueryPoint_finds_circle_and_polygon_fixtures()
    {
        var world = new World();

        var circleBody = world.CreateBody(BodyType.Static);
        circleBody.SetTransform(Vec2.Zero, 0f);
        circleBody.CreateFixture(new CircleShape(1f));

        var triBody = world.CreateBody(BodyType.Static);
        triBody.SetTransform(new Vec2(10, 0), 0f);
        triBody.CreateFixture(new PolygonShape(new[] { new Vec2(0, 0), new Vec2(2, 0), new Vec2(0, 2) }));

        Assert.Single(world.QueryPoint(new Vec2(0.5f, 0.5f)));      // inside the circle
        Assert.Empty(world.QueryPoint(new Vec2(1.2f, 0)));          // outside the circle
        Assert.Single(world.QueryPoint(new Vec2(10.2f, 0.2f)));     // inside the triangle
        Assert.Empty(world.QueryPoint(new Vec2(11, 1)));            // beyond the hypotenuse
    }

    [Fact]
    public void QueryPoint_includes_sensors_and_skips_disabled_bodies()
    {
        var world = new World();
        var trigger = MakeBox(world, Vec2.Zero, def: new FixtureDef { IsSensor = true });
        var hidden = MakeBox(world, new Vec2(0.2f, 0));
        hidden.Enabled = false;

        var hits = world.QueryPoint(Vec2.Zero);

        Assert.Contains(trigger.Fixtures[0], hits);
        Assert.DoesNotContain(hidden.Fixtures[0], hits);
    }

    [Fact]
    public void QueryPoint_applies_shouldHit_filter()
    {
        var world = new World();
        MakeBox(world, Vec2.Zero);

        Assert.Empty(world.QueryPoint(Vec2.Zero, shouldHit: _ => false));
        Assert.Single(world.QueryPoint(Vec2.Zero, shouldHit: _ => true));
    }
}