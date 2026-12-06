using Physics2D;
using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Game2D.Tests;

/// <summary>
/// Behavior tests for <see cref="MouseGrab"/>: velocity-steering drag in the
/// game layer (not a Physics2D joint). Grab hit-tests through
/// <see cref="World.QueryPoint"/> (dynamic/kinematic, non-sensor only), each
/// fixed step steers the grabbed body's LinearVelocity toward the cursor
/// (gain-proportional, clamped to MaxSpeed, dead zone stops jitter), and
/// Release preserves velocity for a natural fling. Run headless against a
/// real World.
/// </summary>
public class MouseGrabTests
{
    private static World MakeWorld() => new() { Gravity = Vec2.Zero };

    /// <summary>Dynamic box crate centered at <paramref name="position"/>.</summary>
    private static Body MakeCrate(World world, Vec2 position, float half = 0.5f)
    {
        var body = world.CreateBody(BodyType.Dynamic);
        body.SetTransform(position, 0f);
        body.CreateFixture(BoxShape.Create(new Vec2(half, half)));
        return body;
    }

    // --- TryGrab ---

    [Fact]
    public void TryGrab_DynamicBodyUnderPoint_Grabs()
    {
        var world = MakeWorld();
        var crate = MakeCrate(world, new Vec2(0, 0));
        var grab = new MouseGrab();

        var ok = grab.TryGrab(world, new Vec2(0.1f, 0.1f));

        Assert.True(ok);
        Assert.True(grab.IsGrabbing);
        Assert.Same(crate, grab.GrabbedBody);
    }

    [Fact]
    public void TryGrab_Miss_ReturnsFalse()
    {
        var world = MakeWorld();
        MakeCrate(world, new Vec2(0, 0));
        var grab = new MouseGrab();

        var ok = grab.TryGrab(world, new Vec2(50, 50));

        Assert.False(ok);
        Assert.False(grab.IsGrabbing);
        Assert.Null(grab.GrabbedBody);
    }

    [Fact]
    public void TryGrab_StaticBody_Rejected()
    {
        var world = MakeWorld();
        var ground = world.CreateBody(BodyType.Static);
        ground.SetTransform(new Vec2(0, -0.5f), 0f);
        ground.CreateFixture(BoxShape.Create(new Vec2(20f, 0.5f)));
        var grab = new MouseGrab();

        var ok = grab.TryGrab(world, new Vec2(0, -0.5f));

        Assert.False(ok);
        Assert.False(grab.IsGrabbing);
    }

    [Fact]
    public void TryGrab_SensorFixture_Rejected()
    {
        var world = MakeWorld();
        var trigger = world.CreateBody(BodyType.Dynamic);
        trigger.SetTransform(new Vec2(0, 0), 0f);
        trigger.CreateFixture(BoxShape.Create(new Vec2(1f, 1f)), new FixtureDef { IsSensor = true });
        var grab = new MouseGrab();

        var ok = grab.TryGrab(world, new Vec2(0, 0));

        Assert.False(ok);
        Assert.False(grab.IsGrabbing);
    }

    [Fact]
    public void TryGrab_WakesSleepingBody()
    {
        var world = MakeWorld();
        var crate = MakeCrate(world, new Vec2(0, 0));
        crate.Sleep();
        var grab = new MouseGrab();

        var ok = grab.TryGrab(world, new Vec2(0, 0));

        Assert.True(ok);
        Assert.False(crate.IsSleeping);
    }

    [Fact]
    public void TryGrab_KinematicBody_Grabs()
    {
        var world = MakeWorld();
        var platform = world.CreateBody(BodyType.Kinematic);
        platform.SetTransform(new Vec2(0, 0), 0f);
        platform.CreateFixture(BoxShape.Create(new Vec2(2f, 0.25f)));
        var grab = new MouseGrab();

        var ok = grab.TryGrab(world, new Vec2(0, 0));

        Assert.True(ok);
        Assert.Same(platform, grab.GrabbedBody);
    }

    [Fact]
    public void TryGrab_WhileAlreadyGrabbing_ReplacesBody()
    {
        var world = MakeWorld();
        var crateA = MakeCrate(world, new Vec2(0, 0));
        var crateB = MakeCrate(world, new Vec2(3, 0));
        var grab = new MouseGrab();
        grab.TryGrab(world, new Vec2(0, 0));

        var ok = grab.TryGrab(world, new Vec2(3, 0));

        Assert.True(ok);
        Assert.Same(crateB, grab.GrabbedBody);
        // The replaced body is no longer steered: updating toward B leaves A untouched.
        grab.Update(new Vec2(3.5f, 0));
        Assert.NotEqual(Vec2.Zero, crateB.LinearVelocity);
        Assert.Equal(Vec2.Zero, crateA.LinearVelocity);
    }

    [Fact]
    public void TryGrab_OverlappingBodies_PicksFirstInBodyOrder()
    {
        var world = MakeWorld();
        var first = MakeCrate(world, new Vec2(0, 0));
        var second = MakeCrate(world, new Vec2(0, 0)); // same spot; QueryPoint returns body (creation) order
        var grab = new MouseGrab();

        var ok = grab.TryGrab(world, new Vec2(0, 0));

        Assert.True(ok);
        Assert.Same(first, grab.GrabbedBody);
        Assert.NotSame(second, grab.GrabbedBody);
    }

    // --- Update (steering) ---

    [Fact]
    public void Update_SetsVelocityProportionalToOffset()
    {
        var world = MakeWorld();
        var crate = MakeCrate(world, new Vec2(0, 0));
        var grab = new MouseGrab { Gain = 10f };
        grab.TryGrab(world, new Vec2(0, 0));

        grab.Update(new Vec2(0.5f, 0.25f));

        // desired = offset * Gain = (5, 2.5); length ~5.59 < MaxSpeed default 20, no clamp.
        Assert.Equal(5f, crate.LinearVelocity.X, 4);
        Assert.Equal(2.5f, crate.LinearVelocity.Y, 4);
    }

    [Fact]
    public void Update_ClampsToMaxSpeed()
    {
        var world = MakeWorld();
        var crate = MakeCrate(world, new Vec2(0, 0));
        var grab = new MouseGrab { MaxSpeed = 5f }; // Gain default 15 -> desired 150 m/s, clamped
        grab.TryGrab(world, new Vec2(0, 0));

        grab.Update(new Vec2(10, 0));

        Assert.Equal(5f, crate.LinearVelocity.X, 4);
        Assert.Equal(0f, crate.LinearVelocity.Y, 4);
    }

    [Fact]
    public void Update_ClampPreservesDirection_Diagonal()
    {
        var world = MakeWorld();
        var crate = MakeCrate(world, new Vec2(0, 0));
        var grab = new MouseGrab { MaxSpeed = 5f };
        grab.TryGrab(world, new Vec2(0, 0));

        grab.Update(new Vec2(10, 10));

        var expected = 5f / MathF.Sqrt(2f); // clamped magnitude along the (1,1) direction
        Assert.Equal(expected, crate.LinearVelocity.X, 3);
        Assert.Equal(expected, crate.LinearVelocity.Y, 3);
    }

    [Fact]
    public void Update_InsideDeadZone_ZeroesVelocity()
    {
        var world = MakeWorld();
        var crate = MakeCrate(world, new Vec2(0, 0));
        crate.LinearVelocity = new Vec2(3, 0); // pre-existing motion must be stopped
        var grab = new MouseGrab { DeadZone = 0.05f };
        grab.TryGrab(world, new Vec2(0, 0));

        grab.Update(new Vec2(0.01f, 0)); // inside the 0.05 m dead zone

        Assert.Equal(Vec2.Zero, crate.LinearVelocity);
    }

    [Fact]
    public void Update_WithoutGrab_IsNoOp()
    {
        var world = MakeWorld();
        var grab = new MouseGrab();

        grab.Update(new Vec2(1, 1)); // must not throw or change state

        Assert.False(grab.IsGrabbing);
        Assert.Null(grab.GrabbedBody);
    }

    [Fact]
    public void Update_WakesSleepingBodyAndMovesIt()
    {
        var world = MakeWorld();
        var crate = MakeCrate(world, new Vec2(0, 0));
        var grab = new MouseGrab { MaxSpeed = 5f };
        grab.TryGrab(world, new Vec2(0, 0));
        crate.Sleep(); // e.g. held still in the dead zone long enough to sleep

        grab.Update(new Vec2(10, 0)); // steering must wake it, or integration skips it
        world.Step(world.FixedTimeStep);

        Assert.False(crate.IsSleeping);
        Assert.Equal(5f * world.FixedTimeStep, crate.Position.X, 4);
    }

    [Fact]
    public void Update_DisabledBody_ReleasesGrab()
    {
        var world = MakeWorld();
        var crate = MakeCrate(world, new Vec2(0, 0));
        var grab = new MouseGrab();
        grab.TryGrab(world, new Vec2(0, 0));

        crate.Enabled = false;
        grab.Update(new Vec2(5, 0));

        Assert.False(grab.IsGrabbing);
        Assert.Null(grab.GrabbedBody);
    }

    // --- Release (fling) ---

    [Fact]
    public void Release_PreservesVelocity_Fling()
    {
        var world = MakeWorld();
        var crate = MakeCrate(world, new Vec2(0, 0));
        var grab = new MouseGrab { MaxSpeed = 5f };
        grab.TryGrab(world, new Vec2(0, 0));
        grab.Update(new Vec2(10, 0)); // steered to (5, 0)

        grab.Release();

        Assert.False(grab.IsGrabbing);
        Assert.Null(grab.GrabbedBody);
        // Fling: velocity kept. Component-wise with precision — the clamp path
        // computes 150 * (5/150), which is inexact in floating point.
        Assert.Equal(5f, crate.LinearVelocity.X, 4);
        Assert.Equal(0f, crate.LinearVelocity.Y, 4);

        // Zero gravity: the body coasts at the release velocity.
        world.Step(world.FixedTimeStep);
        Assert.Equal(5f * world.FixedTimeStep, crate.Position.X, 4);
    }

    [Fact]
    public void Release_WhenNotGrabbing_NoOp()
    {
        var grab = new MouseGrab();

        grab.Release(); // must not throw

        Assert.False(grab.IsGrabbing);
        Assert.Null(grab.GrabbedBody);
    }

    // --- Integration against a real World ---

    [Fact]
    public void Drag_ConvergesToCursor_OverSteps()
    {
        var world = MakeWorld();
        var crate = MakeCrate(world, new Vec2(0, 0));
        var grab = new MouseGrab(); // defaults: Gain 15, MaxSpeed 20, DeadZone 0.05
        grab.TryGrab(world, new Vec2(0, 0));
        var cursor = new Vec2(4, 0);

        for (int i = 0; i < 120; i++)
        {
            grab.Update(cursor);
            world.Step(world.FixedTimeStep);
        }

        // Proportional steering converges monotonically; the body ends inside
        // (or a hair past) the dead zone around the cursor.
        Assert.InRange(crate.Position.X, 3.9f, 4.05f);
        Assert.Equal(0f, crate.Position.Y, 3);
    }
}