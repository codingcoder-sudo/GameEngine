using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

/// <summary>
/// Behavior tests for the world step pipeline: integration, broadphase,
/// narrowphase, solver, sleeping and collision filtering.
/// </summary>
public class WorldTests
{
    private static World MakeWorld() => new() { Gravity = new Vec2(0, -10f) };

    private static Body MakeGround(World world, Vec2 position = default, float angle = 0f,
        FixtureDef? def = null)
    {
        var ground = world.CreateBody(BodyType.Static);
        ground.SetTransform(position, angle);
        ground.CreateFixture(BoxShape.Create(new Vec2(20f, 0.5f)), def ?? new FixtureDef());
        return ground;
    }

    private static Body MakeBox(World world, Vec2 position, float halfX = 0.5f, float halfY = 0.5f,
        FixtureDef? def = null, bool fixedRotation = false)
    {
        var body = world.CreateBody(BodyType.Dynamic);
        body.SetTransform(position, 0f);
        body.CreateFixture(BoxShape.Create(new Vec2(halfX, halfY)), def ?? new FixtureDef());
        if (fixedRotation) body.FixedRotation = true;
        return body;
    }

    // --- integration ---

    [Fact]
    public void Dynamic_body_falls_with_semi_implicit_euler()
    {
        var world = MakeWorld();
        var box = MakeBox(world, new Vec2(0, 10));

        // 60 fixed steps of 1/60 s. M4e2 integrates with sub-steps, so the
        // semi-implicit Euler sum runs at the sub-step rate: N = 60*S
        // sub-steps of h = dt/S, v_n = g*n*h, y = y0 + h * sum(v_n).
        for (int i = 0; i < 60; i++) world.Step(world.FixedTimeStep);

        float dt = world.FixedTimeStep;
        int s = world.SubStepCount;
        float h = dt / s;
        int n = 60 * s;
        float expected = 10f - 10f * h * h * (n * (n + 1) / 2f);
        Assert.Equal(expected, box.Position.Y, 3);
    }

    [Fact]
    public void Static_body_does_not_fall()
    {
        var world = MakeWorld();
        var staticBody = world.CreateBody(BodyType.Static);
        staticBody.SetTransform(new Vec2(3, 5), 0f);
        staticBody.CreateFixture(new CircleShape(0.5f));

        for (int i = 0; i < 60; i++) world.Step(world.FixedTimeStep);

        AssertVec.Equal(new Vec2(3, 5), staticBody.Position);
    }

    [Fact]
    public void Gravity_scale_zero_body_floats()
    {
        var world = MakeWorld();
        var body = MakeBox(world, new Vec2(0, 5));
        body.GravityScale = 0f;

        for (int i = 0; i < 60; i++) world.Step(world.FixedTimeStep);

        Assert.Equal(5f, body.Position.Y, 4);
    }

    [Fact]
    public void Kinematic_body_moves_by_velocity_and_ignores_gravity()
    {
        var world = MakeWorld();
        var body = world.CreateBody(BodyType.Kinematic);
        body.SetTransform(Vec2.Zero, 0f);
        body.CreateFixture(new CircleShape(0.5f));
        body.LinearVelocity = new Vec2(2, 0);

        for (int i = 0; i < 60; i++) world.Step(world.FixedTimeStep);

        Assert.Equal(2f, body.Position.X, 3);
        Assert.Equal(0f, body.Position.Y, 4);
    }

    // --- Update accumulator ---

    [Fact]
    public void Update_runs_exact_fixed_steps_from_the_accumulator()
    {
        var world = MakeWorld();
        var box = MakeBox(world, new Vec2(0, 10));

        world.Update(3f * world.FixedTimeStep);
        Assert.Equal(3, world.StepCount);

        // Sub-stepped semi-implicit Euler: 3 steps * S sub-steps of h = dt/S.
        float dt = world.FixedTimeStep;
        int s = world.SubStepCount;
        float h = dt / s;
        int n = 3 * s;
        float expected = 10f - 10f * h * h * (n * (n + 1) / 2f);
        Assert.Equal(expected, box.Position.Y, 3);

        // Less than one step elapsed: nothing happens.
        world.Update(0.5f * world.FixedTimeStep);
        Assert.Equal(3, world.StepCount);
        Assert.Equal(expected, box.Position.Y, 3);
    }

    [Fact]
    public void Update_clamps_huge_frame_times()
    {
        var world = MakeWorld();
        world.Update(1000f); // must not run 60000 steps
        Assert.InRange(world.StepCount, 10L, 20L);
    }

    // --- collisions and the solver ---

    [Fact]
    public void Box_comes_to_rest_on_static_ground()
    {
        var world = MakeWorld();
        MakeGround(world);
        var box = MakeBox(world, new Vec2(0, 3));

        for (int i = 0; i < 600; i++) world.Step(world.FixedTimeStep);

        // Resting center = ground top (y=0.5) + half height (0.5) = 1.0.
        Assert.InRange(box.Position.Y, 0.95f, 1.05f);
        Assert.True(box.LinearVelocity.Length() < 0.05f, $"velocity {box.LinearVelocity}");
        Assert.InRange(box.Angle, -0.02f, 0.02f);
    }

    [Fact]
    public void Stacked_boxes_stay_stable()
    {
        var world = MakeWorld();
        MakeGround(world);
        var bottom = MakeBox(world, new Vec2(0, 1.05f));
        var top = MakeBox(world, new Vec2(0.02f, 2.1f));

        for (int i = 0; i < 600; i++) world.Step(world.FixedTimeStep);

        // Bottom rests at y=1.0 (ground top 0.5 + half height 0.5),
        // top rests one box height above that.
        Assert.InRange(bottom.Position.Y, 0.9f, 1.1f);
        Assert.InRange(top.Position.Y, 1.85f, 2.15f);
        Assert.True(bottom.LinearVelocity.Length() < 0.1f);
        Assert.True(top.LinearVelocity.Length() < 0.1f);
        Assert.InRange(top.Angle, -0.1f, 0.1f);
    }

    [Fact]
    public void Circle_bounces_with_restitution()
    {
        var world = MakeWorld();
        MakeGround(world);
        var def = new FixtureDef { Restitution = 0.8f };
        var ball = world.CreateBody(BodyType.Dynamic);
        ball.SetTransform(new Vec2(0, 4), 0f);
        ball.CreateFixture(new CircleShape(0.5f), def);

        bool landed = false;
        float maxAfterLanding = 0f;
        for (int i = 0; i < 240; i++)
        {
            float vyBefore = ball.LinearVelocity.Y;
            world.Step(world.FixedTimeStep);
            // First impact: downward velocity flips upward.
            if (!landed && vyBefore < -1f && ball.LinearVelocity.Y > 0f)
                landed = true;
            if (landed)
                maxAfterLanding = MathF.Max(maxAfterLanding, ball.Position.Y);
        }

        Assert.True(landed, "ball never landed");
        // Rest height is y=1.0 (ground top 0.5 + radius 0.5). Rebound from
        // ~7.7 m/s impact at e=0.8 would reach ~2.9 m; allow solver losses.
        Assert.True(maxAfterLanding > 2.0f, $"rebound apex only {maxAfterLanding}");
    }

    [Fact]
    public void High_friction_box_stays_on_shallow_slope()
    {
        var world = MakeWorld();
        float slope = MathF.PI / 9f; // 20 degrees
        var ground = MakeGround(world, new Vec2(0, -0.5f), slope, new FixtureDef { Friction = 1f });

        var def = new FixtureDef { Friction = 1f };
        var box = MakeBox(world, new Vec2(0, 0.8f), def: def);

        for (int i = 0; i < 300; i++) world.Step(world.FixedTimeStep);

        // tan(20 deg) ~ 0.36 << mu 1.0, so the box must not slide away.
        Assert.True(box.Position.X < 0.5f, $"slid to x={box.Position.X}");
        Assert.True(box.Position.Y > 0.15f, $"slid down to y={box.Position.Y}");
        Assert.True(box.LinearVelocity.Length() < 0.1f);
    }

    // --- sleeping ---

    [Fact]
    public void Body_sleeps_after_coming_to_rest()
    {
        var world = MakeWorld();
        MakeGround(world);
        var box = MakeBox(world, new Vec2(0, 3));

        for (int i = 0; i < 720; i++) world.Step(world.FixedTimeStep);

        Assert.True(box.IsSleeping, "box should be asleep after 12 s at rest");
        AssertVec.Equal(Vec2.Zero, box.LinearVelocity);
        Assert.Equal(0f, box.AngularVelocity, 5);
    }

    [Fact]
    public void Impulse_wakes_a_sleeping_body()
    {
        var world = MakeWorld();
        MakeGround(world);
        var box = MakeBox(world, new Vec2(0, 3));
        for (int i = 0; i < 720; i++) world.Step(world.FixedTimeStep);
        Assert.True(box.IsSleeping);

        box.ApplyLinearImpulse(new Vec2(0, 5));
        Assert.False(box.IsSleeping);
    }

    // --- collision filtering ---

    [Fact]
    public void Fixture_mask_excluding_the_ground_lets_the_body_fall_through()
    {
        var world = MakeWorld();
        MakeGround(world); // category 1 (default)

        var def = new FixtureDef { CategoryBits = 2, MaskBits = 4 }; // disjoint from ground
        var box = MakeBox(world, new Vec2(0, 2), def: def);

        for (int i = 0; i < 180; i++) world.Step(world.FixedTimeStep);

        Assert.True(box.Position.Y < -5f, $"body stopped at y={box.Position.Y}");
    }

    [Fact]
    public void Sensor_fixtures_generate_no_contact_forces()
    {
        var world = MakeWorld();
        var sensor = world.CreateBody(BodyType.Static);
        sensor.SetTransform(Vec2.Zero, 0f);
        sensor.CreateFixture(BoxShape.Create(new Vec2(2f, 2f)), new FixtureDef { IsSensor = true });

        var box = MakeBox(world, new Vec2(0, 2));

        for (int i = 0; i < 120; i++) world.Step(world.FixedTimeStep);

        // The dynamic box falls straight through the sensor volume.
        Assert.True(box.Position.Y < -1f, $"stopped inside sensor at y={box.Position.Y}");
        AssertVec.Equal(Vec2.Zero, sensor.Position);
    }

    // --- body management ---

    [Fact]
    public void DestroyBody_removes_it_from_the_simulation()
    {
        var world = MakeWorld();
        var ground = MakeGround(world);
        var box = MakeBox(world, new Vec2(0, 2));
        Assert.Equal(2, world.Bodies.Count);

        world.DestroyBody(ground);
        Assert.Single(world.Bodies);

        for (int i = 0; i < 120; i++) world.Step(world.FixedTimeStep);
        Assert.True(box.Position.Y < -5f, "box should fall once the ground is gone");
    }

    [Fact]
    public void Bodies_get_unique_ids()
    {
        var world = MakeWorld();
        var a = world.CreateBody(BodyType.Dynamic);
        var b = world.CreateBody(BodyType.Dynamic);
        Assert.NotEqual(a.Id, b.Id);
    }
}