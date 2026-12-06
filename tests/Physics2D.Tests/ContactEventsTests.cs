using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

/// <summary>
/// Contact lifecycle event tests: ContactStarted/ContactEnded fire exactly once
/// per begin/end, carry fixture + point + normal data, respect collision
/// filters, and also cover sensor fixtures (which never block motion).
/// </summary>
public class ContactEventsTests
{
    private static Body MakeBox(World world, Vec2 position, Vec2 halfExtents,
        BodyType type = BodyType.Dynamic, FixtureDef? def = null)
    {
        var body = world.CreateBody(type);
        body.SetTransform(position, 0f);
        body.CreateFixture(BoxShape.Create(halfExtents), def ?? new FixtureDef());
        return body;
    }

    private static void StepN(World world, int steps)
    {
        for (int i = 0; i < steps; i++) world.Step(world.FixedTimeStep);
    }

    [Fact]
    public void ContactStarted_fires_once_when_a_box_lands()
    {
        var world = new World();
        MakeBox(world, new Vec2(0, 0), new Vec2(10, 0.5f), BodyType.Static); // ground
        var box = MakeBox(world, new Vec2(0, 5), new Vec2(0.5f, 0.5f));

        int starts = 0;
        ContactEventArgs? lastStart = null;
        world.ContactStarted += e => { starts++; lastStart = e; };

        StepN(world, 120); // box falls, lands, rests

        Assert.Equal(1, starts);
        Assert.NotNull(lastStart);
        Assert.Contains(box.Id, new[] { lastStart!.FixtureA.Body.Id, lastStart.FixtureB.Body.Id });
    }

    [Fact]
    public void ContactEnded_fires_once_when_bodies_separate()
    {
        var world = new World();
        MakeBox(world, new Vec2(0, 0), new Vec2(10, 0.5f), BodyType.Static);
        var box = MakeBox(world, new Vec2(0, 5), new Vec2(0.5f, 0.5f));

        int starts = 0, ends = 0;
        world.ContactStarted += _ => starts++;
        world.ContactEnded += _ => ends++;

        StepN(world, 120);
        Assert.Equal(1, starts);
        Assert.Equal(0, ends);

        // Teleport the box away and step: the contact must end exactly once.
        box.SetTransform(new Vec2(50, 50), 0f);
        StepN(world, 5);
        Assert.Equal(1, ends);

        StepN(world, 60); // still separated: no repeated end events
        Assert.Equal(1, ends);
    }

    [Fact]
    public void ContactEnded_fires_when_a_body_is_destroyed()
    {
        var world = new World();
        MakeBox(world, new Vec2(0, 0), new Vec2(10, 0.5f), BodyType.Static);
        var box = MakeBox(world, new Vec2(0, 5), new Vec2(0.5f, 0.5f));

        int ends = 0;
        world.ContactEnded += _ => ends++;

        StepN(world, 120);
        Assert.Equal(0, ends);

        world.DestroyBody(box);
        Assert.Equal(1, ends);
    }

    [Fact]
    public void EventArgs_carry_fixtures_point_and_normal()
    {
        var world = new World();
        var ground = MakeBox(world, new Vec2(0, 0), new Vec2(10, 0.5f), BodyType.Static);
        var box = MakeBox(world, new Vec2(0, 2), new Vec2(0.5f, 0.5f));

        ContactEventArgs? start = null;
        world.ContactStarted += e => start ??= e;

        StepN(world, 120);

        Assert.NotNull(start);
        // Fixtures are reported in canonical body-id order.
        Assert.Equal(ground.Fixtures[0], start!.FixtureA);
        Assert.Equal(box.Fixtures[0], start.FixtureB);
        // Normal points from A (ground) toward B (box): up.
        Assert.Equal(1f, start.Normal.Y, 3);
        Assert.Equal(0f, start.Normal.X, 3);
        // Contact point sits on the box's bottom face (y ~= 0.5, x within the
        // box footprint since manifolds report corner points).
        Assert.InRange(start.Point.Y, 0f, 1.5f);
        Assert.InRange(start.Point.X, -0.6f, 0.6f);
    }

    [Fact]
    public void CollisionFilter_suppresses_events()
    {
        var world = new World();
        MakeBox(world, new Vec2(0, 0), new Vec2(10, 0.5f), BodyType.Static,
            new FixtureDef { CategoryBits = 1, MaskBits = 2 }); // only collides with category 2
        MakeBox(world, new Vec2(0, 2), new Vec2(0.5f, 0.5f),
            def: new FixtureDef { CategoryBits = 4, MaskBits = uint.MaxValue }); // category 4

        int starts = 0;
        world.ContactStarted += _ => starts++;

        StepN(world, 120);
        Assert.Equal(0, starts);
    }

    [Fact]
    public void Sensor_fires_begin_and_end_while_a_body_passes_through()
    {
        var world = new World { Gravity = Vec2.Zero };
        // Sensor zone: a box-shaped sensor spanning y in [-1, 1] at the origin.
        var sensorBody = MakeBox(world, Vec2.Zero, new Vec2(2, 1), BodyType.Static,
            new FixtureDef { IsSensor = true, UserData = "zone" });
        var traveler = MakeBox(world, new Vec2(0, -5), new Vec2(0.5f, 0.5f));
        traveler.LinearVelocity = new Vec2(0, 4); // drift upward through the zone

        int starts = 0, ends = 0;
        world.ContactStarted += _ => starts++;
        world.ContactEnded += _ => ends++;

        StepN(world, 120); // 2 seconds at 4 m/s: travels 8m, through and past the zone

        Assert.Equal(1, starts);
        Assert.Equal(1, ends);

        // The sensor never blocked motion: the traveler kept going.
        Assert.True(traveler.Position.Y > 1.5f,
            $"traveler should have passed through the sensor, y = {traveler.Position.Y}");
        Assert.Equal(sensorBody.Id, world.Bodies[0].Id);
    }

    [Fact]
    public void Sensor_events_respect_collision_filters()
    {
        var world = new World { Gravity = Vec2.Zero };
        MakeBox(world, Vec2.Zero, new Vec2(2, 1), BodyType.Static,
            new FixtureDef { IsSensor = true, CategoryBits = 1, MaskBits = 2 });
        var traveler = MakeBox(world, new Vec2(0, -5), new Vec2(0.5f, 0.5f),
            def: new FixtureDef { CategoryBits = 4 });
        traveler.LinearVelocity = new Vec2(0, 4);

        int starts = 0, ends = 0;
        world.ContactStarted += _ => starts++;
        world.ContactEnded += _ => ends++;

        StepN(world, 120);
        Assert.Equal(0, starts);
        Assert.Equal(0, ends);
    }
}