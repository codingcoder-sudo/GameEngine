using System.Collections.Generic;
using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

/// <summary>
/// Sandbox-faithful integration scenarios migrated from the M4d3 smoke-run
/// triage harness (SmokeReproTests, deleted 2026-12-06). Bugs #3/#4 were
/// never reproduced headlessly and the user reported them gone; these
/// scenarios are kept as regression coverage for stacks, drops, step-up and
/// wall interactions at sandbox scale. The bug-#2 landing-frame-jump repro
/// was NOT migrated — it is covered permanently by
/// CharacterControllerTests.Jump_on_the_frame_after_landing_only_works_when_Move_runs_first.
/// </summary>
public class IntegrationScenarioTests
{
    private const float CrateHalf = 0.4f;

    private static World MakeWorld() => new() { Gravity = new Vec2(0, -9.81f) };

    /// <summary>Static ground box whose top surface is at <paramref name="topY"/>.</summary>
    private static Body MakeGround(World world, float topY = 0f, float halfWidth = 40f)
    {
        var ground = world.CreateBody(BodyType.Static);
        ground.SetTransform(new Vec2(0, topY - 0.5f), 0f);
        ground.CreateFixture(BoxShape.Create(new Vec2(halfWidth, 0.5f)));
        return ground;
    }

    private static Body MakeCrate(World world, float x, float y)
    {
        var crate = world.CreateBody(BodyType.Dynamic);
        crate.CreateFixture(BoxShape.Create(new Vec2(CrateHalf, CrateHalf)));
        crate.SetTransform(new Vec2(x, y), 0f);
        return crate;
    }

    private static CharacterController MakePlayer(World world, float x, float y)
    {
        var body = world.CreateBody(BodyType.Dynamic);
        body.SetTransform(new Vec2(x, y), 0f);
        return new CharacterController(world, body);
    }

    // ------------------------------------------------------------------
    // Step pillar (sandbox x 44..46, top y = 2): player on a crate beside
    // it steps up, walks across, and drops off the far side.
    // ------------------------------------------------------------------

    [Fact]
    public void Player_on_crate_steps_up_over_the_step_pillar()
    {
        var world = MakeWorld();
        MakeGround(world, topY: 1f, halfWidth: 80f); // must cover x 43..62+
        var pillar = world.CreateBody(BodyType.Static);
        pillar.SetTransform(new Vec2(45f, 1.5f), 0f);
        pillar.CreateFixture(BoxShape.Create(new Vec2(1f, 0.5f))); // x 44..46, y 1..2

        MakeCrate(world, 43.6f, 1.4f); // against the pillar's left face, top y = 1.8
        for (int i = 0; i < 60; i++) world.Step(world.FixedTimeStep);

        var cc = MakePlayer(world, 43.6f, 1.8f + 0.9f + 0.02f); // feet on crate top
        for (int i = 0; i < 30; i++)
        {
            cc.Move(Vec2.Zero);
            world.Step(world.FixedTimeStep);
        }
        Assert.True(cc.IsGrounded, "player should settle grounded on the crate");

        // Verified behavior (2026-12-06): feet at 1.78 on the crate, pillar
        // top at 2.0 -> rise 0.22 m < StepHeight 0.5, so TryStepUp lifts the
        // player onto the pillar (single ~0.94 m snap), the player walks
        // across it, falls off the right side and lands on the ground.
        Vec2 prev = cc.Body.Position;
        float worstDelta = 0f;
        bool everInsidePillar = false;
        for (int i = 0; i < 180; i++)
        {
            cc.Move(new Vec2(6f, 0f));
            world.Step(world.FixedTimeStep);
            float delta = (cc.Body.Position - prev).Length();
            if (delta > worstDelta) worstDelta = delta;
            prev = cc.Body.Position;
            var p = cc.Body.Position;
            if (p.X > 44f && p.X < 46f && p.Y > 1f && p.Y < 2f) everInsidePillar = true;
        }

        Assert.False(everInsidePillar, "player center ended up inside the pillar");
        Assert.True(worstDelta < 1.0f, $"glitch teleport: {worstDelta:F3} m in one step (step-up snap is ~0.94)");
        Assert.True(cc.Body.Position.X > 46.5f, "player should have stepped up and walked past the pillar");
        Assert.True(MathF.Abs(cc.Body.Position.Y - 1.9f) < 0.15f,
            $"player should end standing on the ground (center y ~1.9): y = {cc.Body.Position.Y:F3}");
    }

    // ------------------------------------------------------------------
    // Wall blocking: a player (on a crate or on the ground) pushed into a
    // tall wall must not push through it, and nothing teleports.
    // ------------------------------------------------------------------

    [Fact]
    public void Player_on_crate_pushed_into_a_tall_wall_does_not_push_through()
    {
        // Tall static wall (like the sandbox end walls): face at x = 2.
        var world = MakeWorld();
        MakeGround(world);
        var wall = world.CreateBody(BodyType.Static);
        wall.SetTransform(new Vec2(3, 5), 0f); // spans x 2..4, y 0..10
        wall.CreateFixture(BoxShape.Create(new Vec2(1f, 5f)));
        MakeCrate(world, 1.6f, CrateHalf); // crate against the wall

        var cc = MakePlayer(world, 0f, 1.0f);
        for (int i = 0; i < 60; i++) { cc.Move(Vec2.Zero); world.Step(world.FixedTimeStep); }

        cc.Body.SetTransform(new Vec2(1.6f, 0.8f + 0.9f + 0.02f), 0f); // on the crate
        for (int i = 0; i < 30; i++) { cc.Move(Vec2.Zero); world.Step(world.FixedTimeStep); }
        Assert.True(cc.IsGrounded);

        Vec2 prev = cc.Body.Position;
        float worstDelta = 0f;
        for (int i = 0; i < 180; i++)
        {
            cc.Move(new Vec2(6f, 0f));
            world.Step(world.FixedTimeStep);
            float delta = (cc.Body.Position - prev).Length();
            if (delta > worstDelta) worstDelta = delta;
            prev = cc.Body.Position;
        }

        Assert.True(cc.Body.Position.X + 0.4f <= 2.05f,
            $"player pushed into/through the wall: x = {cc.Body.Position.X:F3}");
        Assert.True(worstDelta < 0.6f, $"glitch teleport: {worstDelta:F3} m in one step");
    }

    [Fact]
    public void Player_pushing_a_crate_against_a_wall_moves_neither_through_it()
    {
        var world = MakeWorld();
        MakeGround(world);
        var wall = world.CreateBody(BodyType.Static);
        wall.SetTransform(new Vec2(4, 5), 0f); // face at x = 3
        wall.CreateFixture(BoxShape.Create(new Vec2(1f, 5f)));
        var crate = MakeCrate(world, 2.5f, CrateHalf);

        var cc = MakePlayer(world, 0f, 1.0f);
        for (int i = 0; i < 60; i++) { cc.Move(Vec2.Zero); world.Step(world.FixedTimeStep); }

        Vec2 prev = cc.Body.Position;
        float worstDelta = 0f;
        for (int i = 0; i < 300; i++)
        {
            cc.Move(new Vec2(6f, 0f));
            world.Step(world.FixedTimeStep);
            float delta = (cc.Body.Position - prev).Length();
            if (delta > worstDelta) worstDelta = delta;
            prev = cc.Body.Position;
        }

        Assert.True(crate.Position.X + CrateHalf <= 3.05f,
            $"crate pushed through wall: {crate.Position.X:F3}");
        Assert.True(cc.Body.Position.X + 0.4f <= 3.05f,
            $"player pushed through wall: {cc.Body.Position.X:F3}");
        Assert.True(worstDelta < 0.6f, $"glitch teleport: {worstDelta:F3} m in one step");
    }

    // ------------------------------------------------------------------
    // Drops onto stacks: the sandbox pyramid and crate rows, from normal
    // and extreme heights, with and without horizontal input, plus a
    // pure-dynamic variant that isolates the engine from the controller.
    // ------------------------------------------------------------------

    [Fact]
    public void Player_dropped_onto_the_sandbox_pyramid_does_not_fall_through()
    {
        // Exact sandbox pyramid (re-centered at x=0), ground top y=1:
        // bottom row y=1.5, middle y=2.35, apex y=3.2.
        var world = MakeWorld();
        MakeGround(world, topY: 1f);
        var crates = new List<Body>
        {
            MakeCrate(world, -0.8f, 1.5f), MakeCrate(world, 0f, 1.5f), MakeCrate(world, 0.8f, 1.5f),
            MakeCrate(world, -0.8f, 2.35f), MakeCrate(world, 0f, 2.35f),
            MakeCrate(world, 0f, 3.2f),
        };
        for (int i = 0; i < 150; i++) world.Step(world.FixedTimeStep); // settle + sleep

        // Drop from the y=7 platform height onto the apex (apex top ~3.6).
        var cc = MakePlayer(world, 0f, 7f + 2f);
        for (int i = 0; i < 300; i++)
        {
            cc.Move(Vec2.Zero);
            world.Step(world.FixedTimeStep);
        }

        Assert.True(cc.Body.Position.Y > 2.5f,
            $"player fell through the pyramid: y = {cc.Body.Position.Y:F3}");
    }

    [Theory]
    [InlineData(0)] // drop on the left crate
    [InlineData(1)] // drop on the seam between crates 0 and 1
    [InlineData(2)] // drop on the right crate
    [InlineData(3)] // drop beyond the row (control: should hit the ground)
    public void Player_dropped_onto_a_crate_row_does_not_fall_through(int dropIndex)
    {
        var world = MakeWorld();
        MakeGround(world);

        var crates = new List<Body>();
        for (int i = 0; i < 4; i++)
            crates.Add(MakeCrate(world, i * 0.8f, CrateHalf));
        for (int i = 0; i < 90; i++) world.Step(world.FixedTimeStep); // settle + sleep

        float dropX = dropIndex <= 2 ? crates[dropIndex].Position.X : crates[3].Position.X + 0.8f;
        // True seam between crates 0 and 1 (the scratch harness's "+0.4"
        // landed on crate 1's center instead — fixed during migration).
        if (dropIndex == 1) dropX = (crates[0].Position.X + crates[1].Position.X) * 0.5f;
        var cc = MakePlayer(world, dropX, 0.8f + 2.5f + 0.9f);

        for (int i = 0; i < 240; i++)
        {
            cc.Move(Vec2.Zero);
            world.Step(world.FixedTimeStep);
        }

        if (dropIndex <= 2)
        {
            Assert.True(cc.Body.Position.Y > 1.2f,
                $"player fell through the crate row (drop {dropIndex}): y = {cc.Body.Position.Y:F3}");
            Assert.True(cc.IsGrounded);
        }
    }

    [Fact]
    public void Fast_fall_onto_a_crate_row_does_not_punch_through()
    {
        // Drop from very high: impact speed ~15 m/s, near the fall clamp —
        // also crosses the default CCD sweep threshold (0.2 m/step).
        var world = MakeWorld();
        MakeGround(world);
        var crates = new List<Body>();
        for (int i = 0; i < 4; i++)
            crates.Add(MakeCrate(world, i * 0.8f, CrateHalf));
        for (int i = 0; i < 90; i++) world.Step(world.FixedTimeStep);

        var cc = MakePlayer(world, 0.8f, 14f); // feet ~13.1 m up
        for (int i = 0; i < 300; i++)
        {
            cc.Move(Vec2.Zero);
            world.Step(world.FixedTimeStep);
        }

        Assert.True(cc.Body.Position.Y > 1.2f,
            $"fast fall punched through the row: y = {cc.Body.Position.Y:F3}");
    }

    [Fact]
    public void Player_dropped_onto_a_crate_row_while_running_right_does_not_fall_through()
    {
        // Horizontal input during the fall: clips crate corners on the way down.
        var world = MakeWorld();
        MakeGround(world);
        var crates = new List<Body>();
        for (int i = 0; i < 4; i++)
            crates.Add(MakeCrate(world, i * 0.8f, CrateHalf));
        for (int i = 0; i < 90; i++) world.Step(world.FixedTimeStep);

        var cc = MakePlayer(world, -1.2f, 0.8f + 2.5f + 0.9f);
        for (int i = 0; i < 300; i++)
        {
            cc.Move(new Vec2(6f, 0f)); // holding D the whole way down
            world.Step(world.FixedTimeStep);
        }

        Assert.True(cc.Body.Position.Y > 0.5f,
            $"player ended up below the row: y = {cc.Body.Position.Y:F3}");
    }

    [Fact]
    public void Pure_dynamic_body_dropped_onto_a_crate_row_does_not_fall_through()
    {
        // Isolates engine vs controller: drop a plain dynamic box (no
        // CharacterController) onto a settled row.
        var world = MakeWorld();
        MakeGround(world);
        var crates = new List<Body>();
        for (int i = 0; i < 4; i++)
            crates.Add(MakeCrate(world, i * 0.8f, CrateHalf));
        for (int i = 0; i < 90; i++) world.Step(world.FixedTimeStep);

        var dropper = world.CreateBody(BodyType.Dynamic);
        dropper.CreateFixture(BoxShape.Create(new Vec2(0.4f, 0.9f))); // player-sized box
        dropper.SetTransform(new Vec2(crates[1].Position.X, 0.8f + 2.5f + 0.9f), 0f);

        for (int i = 0; i < 240; i++) world.Step(world.FixedTimeStep);

        Assert.True(dropper.Position.Y > 1.2f,
            $"pure dynamic body fell through the row: y = {dropper.Position.Y:F3}");
    }
}