using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

/// <summary>
/// Behavior tests for the one-way platform rule gated in World.UpdateContacts:
/// catch from above, pass-through from below (jumping) and from the side,
/// ContactEnded when jumping out of a resting contact, and the travel
/// allowance that catches fast falls instead of tunnelling.
/// </summary>
public class OneWayPlatformTests
{
    private static World MakeWorld() => new() { Gravity = new Vec2(0, -10f) };

    /// <summary>Static one-way platform; its top surface is at position.Y + halfExtents.Y.</summary>
    private static Body MakeOneWayPlatform(World world, Vec2 position, Vec2 halfExtents)
    {
        var platform = world.CreateBody(BodyType.Static);
        platform.SetTransform(position, 0f);
        platform.CreateFixture(BoxShape.Create(halfExtents), new FixtureDef { IsOneWay = true });
        return platform;
    }

    private static Body MakeBox(World world, Vec2 position, Vec2 halfExtents,
        BodyType type = BodyType.Dynamic)
    {
        var body = world.CreateBody(type);
        body.SetTransform(position, 0f);
        body.CreateFixture(BoxShape.Create(halfExtents));
        return body;
    }

    [Fact]
    public void Body_falls_onto_one_way_platform_and_rests()
    {
        var world = MakeWorld();
        MakeOneWayPlatform(world, new Vec2(0, 0), new Vec2(4, 0.25f)); // top at 0.25
        var box = MakeBox(world, new Vec2(0, 3), new Vec2(0.5f, 0.5f));

        for (int i = 0; i < 240; i++) world.Step(world.FixedTimeStep);

        // Rest center = platform top (0.25) + half height (0.5) = 0.75;
        // the soft contact's spring-damper settles the box less than a
        // millimeter into the surface.
        Assert.InRange(box.Position.Y, 0.7f, 0.8f);
        Assert.Equal(0f, box.LinearVelocity.Y, 1);
    }

    [Fact]
    public void Body_rising_through_platform_is_not_blocked()
    {
        var world = MakeWorld();
        MakeOneWayPlatform(world, new Vec2(0, 2), new Vec2(4, 0.25f)); // platform y 1.75..2.25
        var box = MakeBox(world, new Vec2(0, 0), new Vec2(0.5f, 0.5f));
        box.LinearVelocity = new Vec2(0, 12);

        int started = 0, ended = 0;
        world.ContactStarted += _ => started++;
        world.ContactEnded += _ => ended++;

        // One second of flight: the body rises straight through the platform.
        for (int i = 0; i < 60; i++) world.Step(world.FixedTimeStep);

        Assert.True(box.Position.Y > 2.75f, $"expected body above platform, Y={box.Position.Y}");
        Assert.Equal(0, started);
        Assert.Equal(0, ended);
    }

    [Fact]
    public void Body_moving_sideways_passes_through_platform_side()
    {
        var world = new World { Gravity = default }; // no gravity: purely horizontal motion
        MakeOneWayPlatform(world, new Vec2(0, 0), new Vec2(2, 0.25f)); // spans x -2..2, y -0.25..0.25

        // Box travels at the platform's mid-height: it must pass through the side.
        var box = MakeBox(world, new Vec2(-4, 0), new Vec2(0.25f, 0.25f));
        box.LinearVelocity = new Vec2(6, 0);

        int started = 0;
        world.ContactStarted += _ => started++;

        for (int i = 0; i < 120; i++) world.Step(world.FixedTimeStep);

        Assert.Equal(0, started);
        Assert.True(box.Position.X > 2.25f, $"body should have passed through the side, X={box.Position.X}");
    }

    [Fact]
    public void ContactEnded_fires_when_jumping_through_platform_from_rest()
    {
        var world = MakeWorld();
        MakeOneWayPlatform(world, new Vec2(0, 0), new Vec2(4, 0.25f)); // top at 0.25
        var box = MakeBox(world, new Vec2(0, 2), new Vec2(0.5f, 0.5f));

        // Settle on top first.
        for (int i = 0; i < 120; i++) world.Step(world.FixedTimeStep);
        // Ideal rest center 0.75; soft contacts settle sub-millimeter in.
        Assert.InRange(box.Position.Y, 0.7f, 0.8f);

        int started = 0, ended = 0;
        world.ContactStarted += _ => started++;
        world.ContactEnded += _ => ended++;

        box.WakeUp();
        box.LinearVelocity = new Vec2(0, 10);

        // Rise until clearly above the platform.
        for (int i = 0; i < 60 && box.Position.Y < 1.5f; i++) world.Step(world.FixedTimeStep);

        Assert.Equal(1, ended);   // the resting contact ended
        Assert.Equal(0, started); // nothing re-caught while rising

        // Sanity: it falls back and is caught on top exactly once.
        for (int i = 0; i < 240; i++) world.Step(world.FixedTimeStep);

        Assert.Equal(1, started);
        // Ideal rest center 0.75; soft contacts settle sub-millimeter in.
        Assert.InRange(box.Position.Y, 0.7f, 0.8f);
    }

    [Fact]
    public void Fast_fall_is_caught_not_tunneled()
    {
        var world = MakeWorld();
        MakeOneWayPlatform(world, new Vec2(0, 0), new Vec2(6, 0.25f)); // top at 0.25
        var box = MakeBox(world, new Vec2(0, 8), new Vec2(0.5f, 0.5f));

        float minY = float.MaxValue;
        for (int i = 0; i < 300; i++)
        {
            world.Step(world.FixedTimeStep);
            minY = System.Math.Min(minY, box.Position.Y);
        }

        // Impact speed ~12 m/s => ~0.2 m of travel per step; the gate's travel
        // allowance must catch the body instead of letting it tunnel through.
        Assert.True(minY > 0f, $"body tunnelled through the platform (min Y {minY})");
        // Ideal rest center 0.75; soft contacts settle sub-millimeter in.
        Assert.InRange(box.Position.Y, 0.7f, 0.8f);
    }
}