using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

/// <summary>
/// Behavior tests for the v1 character controller: a dynamic body with an
/// enforced FixedRotation whose box fixture collides through the regular
/// solver, plus controller assists (ground probe, snap-to-ground, step-up,
/// jump) built on raycasts. One-way interop rides the existing contact
/// gating. Default def: 0.8 x 1.8 box, density 1, StepHeight 0.5,
/// SnapToGroundDistance 0.5, MaxFallSpeed 40, GroundCheckDistance 0.1.
/// </summary>
public class CharacterControllerTests
{
    private static World MakeWorld() => new() { Gravity = new Vec2(0, -10f) };

    /// <summary>Static ground box whose top surface is at <paramref name="topY"/>.</summary>
    private static Body MakeGround(World world, float topY = 0f, float halfWidth = 20f)
    {
        var ground = world.CreateBody(BodyType.Static);
        ground.SetTransform(new Vec2(0, topY - 0.5f), 0f);
        ground.CreateFixture(BoxShape.Create(new Vec2(halfWidth, 0.5f)));
        return ground;
    }

    private static Body MakeCharacter(World world, Vec2 position)
    {
        var body = world.CreateBody(BodyType.Dynamic);
        body.SetTransform(position, 0f);
        return body;
    }

    private static void Settle(World world, CharacterController cc, int steps = 30)
    {
        for (int i = 0; i < steps; i++)
        {
            cc.Move(Vec2.Zero);
            world.Step(world.FixedTimeStep);
        }
    }

    // --- Construction ---

    [Fact]
    public void Constructor_creates_a_box_fixture_and_enforces_fixed_rotation()
    {
        var world = MakeWorld();
        var body = world.CreateBody(BodyType.Dynamic);
        body.SetTransform(new Vec2(0, 5), 0f);

        var cc = new CharacterController(world, body);

        Assert.Single(body.Fixtures);
        Assert.True(body.FixedRotation);
        // Default def: 0.8 x 1.8 box at density 1.
        Assert.Equal(0.8f * 1.8f, body.Mass, 2);
        Assert.NotNull(cc);
    }

    [Fact]
    public void Constructor_keeps_existing_fixtures()
    {
        var world = MakeWorld();
        var body = world.CreateBody(BodyType.Dynamic);
        body.SetTransform(Vec2.Zero, 0f);
        body.CreateFixture(new CircleShape(0.5f));

        _ = new CharacterController(world, body);

        Assert.Single(body.Fixtures); // no extra box was added
    }

    // --- Walking ---

    [Fact]
    public void Move_walks_the_character_toward_the_desired_velocity()
    {
        var world = MakeWorld();
        var ground = MakeGround(world);
        var body = MakeCharacter(world, new Vec2(0, 1.0f));
        var cc = new CharacterController(world, body);

        Settle(world, cc);
        Assert.True(cc.IsGrounded);
        Assert.Equal(ground.Fixtures[0], cc.GroundFixture);

        float startX = body.Position.X;
        for (int i = 0; i < 60; i++)
        {
            cc.Move(new Vec2(4, 0));
            world.Step(world.FixedTimeStep);
        }

        // 4 m/s for one second; the solver's slop and friction make it slightly less.
        Assert.InRange(body.Position.X - startX, 3.7f, 4.1f);
        Assert.True(cc.IsGrounded);
    }

    [Fact]
    public void Move_is_blocked_by_a_wall()
    {
        var world = MakeWorld();
        MakeGround(world);
        var wall = world.CreateBody(BodyType.Static);
        wall.SetTransform(new Vec2(3, 1), 0f); // spans x 2.5..3.5, y 0..2
        wall.CreateFixture(BoxShape.Create(new Vec2(0.5f, 1f)));

        var body = MakeCharacter(world, new Vec2(0, 1.0f));
        var cc = new CharacterController(world, body);
        Settle(world, cc);

        for (int i = 0; i < 180; i++)
        {
            cc.Move(new Vec2(4, 0));
            world.Step(world.FixedTimeStep);
        }

        // Right edge (center + 0.4) rests against the wall face at 2.5,
        // allowing up to LinearSlop of penetration.
        Assert.InRange(body.Position.X, 2.5f - 0.4f - 0.05f, 2.5f - 0.4f + 0.02f);
        Assert.InRange(body.Position.Y, 0.8f, 1.0f); // never climbed it
    }

    // --- Step-up ---

    [Fact]
    public void Step_up_climbs_a_low_ledge()
    {
        var world = MakeWorld();
        MakeGround(world);
        // Step: top surface at y=0.4, spanning x 2..20.
        var step = world.CreateBody(BodyType.Static);
        step.SetTransform(new Vec2(11, -0.1f), 0f);
        step.CreateFixture(BoxShape.Create(new Vec2(9, 0.5f))); // spans y -0.6..0.4

        var body = MakeCharacter(world, new Vec2(0, 1.0f));
        var cc = new CharacterController(world, body);
        Settle(world, cc);

        for (int i = 0; i < 90; i++)
        {
            cc.Move(new Vec2(4, 0));
            world.Step(world.FixedTimeStep);
        }

        // Should have climbed the 0.4 m ledge (<= StepHeight 0.5) and be
        // walking on top of it (feet 0.4 -> center ~1.3).
        Assert.True(body.Position.X > 2.5f, $"expected to climb past x=2.5, got {body.Position.X}");
        Assert.InRange(body.Position.Y, 1.2f, 1.5f);
        Assert.True(cc.IsGrounded);
    }

    [Fact]
    public void Step_up_is_blocked_by_a_high_wall()
    {
        var world = MakeWorld();
        MakeGround(world);
        // Wall: 1.0 m tall (higher than StepHeight 0.5).
        var wall = world.CreateBody(BodyType.Static);
        wall.SetTransform(new Vec2(3, 0.5f), 0f); // spans y 0..1
        wall.CreateFixture(BoxShape.Create(new Vec2(0.5f, 0.5f)));

        var body = MakeCharacter(world, new Vec2(0, 1.0f));
        var cc = new CharacterController(world, body);
        Settle(world, cc);

        for (int i = 0; i < 90; i++)
        {
            cc.Move(new Vec2(4, 0));
            world.Step(world.FixedTimeStep);
        }

        // Blocked at the wall face (x=2.5): center rests near 2.1.
        Assert.InRange(body.Position.X, 2.0f, 2.2f);
        Assert.InRange(body.Position.Y, 0.85f, 0.95f); // still on the ground
    }

    [Fact]
    public void Step_up_is_cancelled_by_a_ceiling()
    {
        var world = MakeWorld();
        MakeGround(world);
        // Step: top surface at y=0.4, spanning x 2..20.
        var step = world.CreateBody(BodyType.Static);
        step.SetTransform(new Vec2(11, -0.1f), 0f);
        step.CreateFixture(BoxShape.Create(new Vec2(9, 0.5f)));

        // Ceiling: bottom at y=1.9, spanning x 2..20. Headroom over the step
        // is 1.5 m — less than the 1.8 m character — so the lift must cancel.
        var ceiling = world.CreateBody(BodyType.Static);
        ceiling.SetTransform(new Vec2(11, 2.15f), 0f);
        ceiling.CreateFixture(BoxShape.Create(new Vec2(9, 0.25f))); // spans y 1.9..2.4

        var body = MakeCharacter(world, new Vec2(0, 1.0f));
        var cc = new CharacterController(world, body);
        Settle(world, cc);

        for (int i = 0; i < 90; i++)
        {
            cc.Move(new Vec2(4, 0));
            world.Step(world.FixedTimeStep);
        }

        // Blocked at the step face (x=2.0): center rests near 1.6.
        Assert.InRange(body.Position.X, 1.5f, 1.7f);
        Assert.InRange(body.Position.Y, 0.85f, 0.95f);
    }

    // --- Snap-to-ground ---

    [Fact]
    public void Snap_to_ground_attaches_after_a_small_drop()
    {
        var world = MakeWorld();
        // Two-tier ground: left tier top at y=0 (x -10..0), right tier top
        // at y=-0.3 (x 0..10). The 0.3 m drop is within SnapToGroundDistance.
        var left = world.CreateBody(BodyType.Static);
        left.SetTransform(new Vec2(-5, -0.5f), 0f);
        left.CreateFixture(BoxShape.Create(new Vec2(5, 0.5f)));

        var right = world.CreateBody(BodyType.Static);
        right.SetTransform(new Vec2(5, -0.8f), 0f);
        right.CreateFixture(BoxShape.Create(new Vec2(5, 0.5f)));

        var body = MakeCharacter(world, new Vec2(-2, 1.0f));
        var cc = new CharacterController(world, body);
        Settle(world, cc);
        Assert.True(cc.IsGrounded);

        // Walk right off the ledge; snap should keep the character grounded.
        bool everAirborne = false;
        for (int i = 0; i < 60; i++)
        {
            cc.Move(new Vec2(4, 0));
            world.Step(world.FixedTimeStep);
            if (!cc.IsGrounded) everAirborne = true;
        }

        // Snap re-grounds within the same Move, so IsGrounded never drops.
        Assert.False(everAirborne, "snap-to-ground should prevent any airborne frame on a 0.3 m drop");
        Assert.True(body.Position.X > 0.5f);
        Assert.InRange(body.Position.Y, 0.5f, 0.7f); // feet at -0.3 -> center ~0.6
        Assert.True(cc.IsGrounded);
    }

    [Fact]
    public void Snap_to_ground_does_not_attach_after_a_large_drop()
    {
        var world = MakeWorld();
        // Left tier top at y=0 (x -10..0); right tier top at y=-2.0 (x 0..10).
        // The 2.0 m drop is beyond SnapToGroundDistance — no snap allowed.
        var left = world.CreateBody(BodyType.Static);
        left.SetTransform(new Vec2(-5, -0.5f), 0f);
        left.CreateFixture(BoxShape.Create(new Vec2(5, 0.5f)));

        var right = world.CreateBody(BodyType.Static);
        right.SetTransform(new Vec2(5, -2.5f), 0f);
        right.CreateFixture(BoxShape.Create(new Vec2(5, 0.5f)));

        var body = MakeCharacter(world, new Vec2(-2, 1.0f));
        var cc = new CharacterController(world, body);
        Settle(world, cc);

        // Walk off the ledge and fall; track the longest airborne streak.
        int maxAirborneStreak = 0, currentStreak = 0;
        for (int i = 0; i < 150; i++)
        {
            cc.Move(new Vec2(4, 0));
            world.Step(world.FixedTimeStep);
            if (cc.IsGrounded) currentStreak = 0;
            else
            {
                currentStreak++;
                maxAirborneStreak = System.Math.Max(maxAirborneStreak, currentStreak);
            }
        }

        // A 2 m fall takes ~38 steps; snapping is not allowed to interrupt it.
        Assert.True(maxAirborneStreak >= 10, $"expected a long fall, got streak {maxAirborneStreak}");
        // ...and the character eventually lands on the lower tier (top -2.0).
        Assert.True(cc.IsGrounded);
        Assert.InRange(body.Position.Y, -1.2f, -1.0f);
    }

    // --- Jump ---

    [Fact]
    public void Jump_launches_the_character_and_they_land_again()
    {
        var world = MakeWorld();
        MakeGround(world);
        var body = MakeCharacter(world, new Vec2(0, 1.0f));
        var cc = new CharacterController(world, body);
        Settle(world, cc);
        Assert.True(cc.IsGrounded);

        float startY = body.Position.Y;
        cc.Jump(8f);
        Assert.True(body.LinearVelocity.Y > 7f); // impulse applied

        // Full arc for v0=8, g=10 is ~1.6 s; 120 steps is plenty to re-land.
        for (int i = 0; i < 120; i++)
        {
            cc.Move(Vec2.Zero);
            world.Step(world.FixedTimeStep);
        }

        Assert.InRange(body.Position.Y, startY - 0.1f, startY + 0.1f);
        Assert.True(cc.IsGrounded);
    }

    [Fact]
    public void Jump_in_air_is_a_noop()
    {
        var world = MakeWorld();
        MakeGround(world);
        var body = MakeCharacter(world, new Vec2(0, 1.0f));
        var cc = new CharacterController(world, body);
        Settle(world, cc);

        cc.Jump(8f);
        for (int i = 0; i < 10; i++)
        {
            cc.Move(Vec2.Zero);
            world.Step(world.FixedTimeStep);
        }

        Assert.False(cc.IsGrounded); // in the air
        float velocityBefore = body.LinearVelocity.Y;
        cc.Jump(8f); // should do nothing
        Assert.Equal(velocityBefore, body.LinearVelocity.Y, 3);
    }

    [Fact]
    public void Jump_on_the_frame_after_landing_only_works_when_Move_runs_first()
    {
        // Regression for the M4d3 smoke bug: SandboxScene.Update used to call
        // Jump before Move, so a Space press on the frame after landing read
        // the previous frame's stale IsGrounded=false and was dropped.
        // Jump reads IsGrounded, which is only refreshed by Move — scenes must
        // therefore call Move before Jump. This test pins both orderings.
        static (World world, CharacterController cc, Body body) MakeFallingPlayer()
        {
            var world = MakeWorld();
            MakeGround(world);
            var body = MakeCharacter(world, new Vec2(0, 1.01f)); // feet 0.11 up (halfHeight 0.9)
            body.LinearVelocity = new Vec2(0, -6.6f); // lands during the next step
            var cc = new CharacterController(world, body);
            return (world, cc, body);
        }

        // Old (buggy) ordering: Jump BEFORE Move — landing-frame press dropped.
        {
            var (world, cc, body) = MakeFallingPlayer();
            cc.Move(Vec2.Zero); // frame 1: airborne
            world.Step(world.FixedTimeStep); // body lands during this step
            Assert.False(cc.IsGrounded); // Move saw airborne on frame 1

            cc.Jump(8f); // frame 2: press arrives; stale grounded=false
            Assert.True(body.LinearVelocity.Y < 1f,
                $"old ordering drops the jump, vy = {body.LinearVelocity.Y:F3}");
        }

        // New (fixed) ordering: Move BEFORE Jump — landing-frame press fires.
        {
            var (world, cc, body) = MakeFallingPlayer();
            cc.Move(Vec2.Zero); // frame 1: airborne
            world.Step(world.FixedTimeStep); // body lands during this step

            cc.Move(Vec2.Zero); // frame 2: Move first → grounds the body
            Assert.True(cc.IsGrounded);
            cc.Jump(8f);
            Assert.True(body.LinearVelocity.Y > 7f,
                $"fixed ordering fires the jump, vy = {body.LinearVelocity.Y:F3}");
        }
    }

    // --- One-way platform interop ---

    [Fact]
    public void Character_lands_on_a_one_way_platform_from_above()
    {
        var world = MakeWorld();
        MakeGround(world);
        var platform = world.CreateBody(BodyType.Static);
        platform.SetTransform(new Vec2(0, 2.5f), 0f);
        platform.CreateFixture(BoxShape.Create(new Vec2(2, 0.25f)), new FixtureDef { IsOneWay = true });

        var body = MakeCharacter(world, new Vec2(0, 4.0f));
        var cc = new CharacterController(world, body);

        // Fall onto the platform from above.
        for (int i = 0; i < 60; i++)
        {
            cc.Move(Vec2.Zero);
            world.Step(world.FixedTimeStep);
        }

        // Should rest on top (top 2.75 -> center ~3.65).
        Assert.InRange(body.Position.Y, 3.5f, 3.8f);
        Assert.True(cc.IsGrounded);
        Assert.Equal(platform.Fixtures[0], cc.GroundFixture);
    }

    [Fact]
    public void Character_jumps_through_a_one_way_platform_from_below()
    {
        var world = MakeWorld();
        MakeGround(world);
        var platform = world.CreateBody(BodyType.Static);
        platform.SetTransform(new Vec2(0, 2.5f), 0f);
        platform.CreateFixture(BoxShape.Create(new Vec2(2, 0.25f)), new FixtureDef { IsOneWay = true });

        var body = MakeCharacter(world, new Vec2(0, 1.0f));
        var cc = new CharacterController(world, body);
        Settle(world, cc);

        // Jump (apex ~3.2 m above the feet) passes up through the platform
        // (bottom 2.25) and lands on its top surface.
        cc.Jump(8f);
        for (int i = 0; i < 120; i++)
        {
            cc.Move(Vec2.Zero);
            world.Step(world.FixedTimeStep);
        }

        Assert.InRange(body.Position.Y, 3.5f, 3.8f);
        Assert.True(cc.IsGrounded);
        Assert.Equal(platform.Fixtures[0], cc.GroundFixture);
    }

    // --- Dynamic body interactions ---

    [Fact]
    public void Character_pushes_a_dynamic_crate()
    {
        var world = MakeWorld();
        MakeGround(world);
        var crate = world.CreateBody(BodyType.Dynamic);
        crate.SetTransform(new Vec2(2, 0.5f), 0f);
        crate.CreateFixture(BoxShape.Create(new Vec2(0.5f, 0.5f)));

        var body = MakeCharacter(world, new Vec2(0, 1.0f));
        var cc = new CharacterController(world, body);
        Settle(world, cc);

        float crateStartX = crate.Position.X;

        for (int i = 0; i < 90; i++)
        {
            cc.Move(new Vec2(4, 0));
            world.Step(world.FixedTimeStep);
        }

        // The character (mass 1.44, velocity re-driven each step) shoves the
        // crate along the ground; it must not act as an immovable wall.
        Assert.True(crate.Position.X > crateStartX + 0.3f,
            $"crate barely moved: {crate.Position.X - crateStartX}");
        Assert.True(body.Position.X > 1.5f);
    }

    // --- Velocity clamping ---

    [Fact]
    public void Move_clamps_fall_speed_to_MaxFallSpeed()
    {
        var world = MakeWorld();
        var def = new CharacterControllerDef { MaxFallSpeed = 5f };
        // No ground: the character falls freely.
        var body = MakeCharacter(world, new Vec2(0, 10f));
        var cc = new CharacterController(world, body, def);

        // Free fall for 2 s would reach ~20 m/s; the clamp must hold it near 5.
        for (int i = 0; i < 120; i++)
        {
            cc.Move(Vec2.Zero);
            world.Step(world.FixedTimeStep);
        }

        // Move clamps to -MaxFallSpeed; the step's gravity adds one dt of
        // acceleration before we observe it, so allow ~0.2 of slack.
        Assert.InRange(body.LinearVelocity.Y, -5.2f, -4.8f);
    }

    // --- Sleeping interaction ---

    [Fact]
    public void Move_wakes_a_sleeping_character()
    {
        var world = MakeWorld();
        MakeGround(world);
        var body = MakeCharacter(world, new Vec2(0, 1.0f));
        var cc = new CharacterController(world, body);
        Settle(world, cc);

        // Step without Move (which would wake the body every frame) until the
        // body falls asleep (TimeToSleep default 0.5 s).
        for (int i = 0; i < 60; i++)
        {
            world.Step(world.FixedTimeStep);
        }

        Assert.True(body.IsSleeping);

        // Move must wake it so input is obeyed.
        cc.Move(new Vec2(4, 0));
        Assert.False(body.IsSleeping);
        world.Step(world.FixedTimeStep);

        Assert.True(body.Position.X > 0.01f);
    }
}