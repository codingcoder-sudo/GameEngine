using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

/// <summary>
/// Continuous collision detection (M4e1): bodies moving further than the
/// thinnest geometry per step must not tunnel through it. The sweep rolls a
/// fast body back to its first-touching pose; the normal solver then handles
/// the stop/bounce. See DESIGN.md "M4e1 — CCD".
/// </summary>
public class CcdTests
{
    private static World MakeWorld(Vec2 gravity) => new() { Gravity = gravity };

    private static Body MakeGround(World world, float halfWidth = 50f)
    {
        var ground = world.CreateBody(BodyType.Static);
        ground.SetTransform(new Vec2(0, -0.5f), 0f); // top surface at y = 0
        ground.CreateFixture(BoxShape.Create(new Vec2(halfWidth, 0.5f)));
        return ground;
    }

    private static Body MakeBox(World world, Vec2 position, float halfX, float halfY,
        FixtureDef? def = null, bool fixedRotation = true)
    {
        var body = world.CreateBody(BodyType.Dynamic);
        body.SetTransform(position, 0f);
        body.CreateFixture(BoxShape.Create(new Vec2(halfX, halfY)), def ?? new FixtureDef());
        if (fixedRotation) body.FixedRotation = true;
        return body;
    }

    /// <summary>1 m thick static wall spanning x 9.5..10.5.</summary>
    private static Body MakeWall(World world, float halfHeight = 1f)
    {
        var wall = world.CreateBody(BodyType.Static);
        wall.SetTransform(new Vec2(10f, halfHeight), 0f);
        wall.CreateFixture(BoxShape.Create(new Vec2(0.5f, halfHeight)));
        return wall;
    }

    // Catches: a body whose per-step displacement exceeds the wall thickness
    // ends up on the far side (tunneled) instead of stopped at the near face.
    // Hand-derived: 100 m/s = 1.667 m/step; wall face at x = 9.5; crate half
    // width 0.5 → correct rest centre is x ≈ 9.0 (soft contacts allow
    // sub-millimeter rest penetration inside the face).
    [Fact]
    public void Fast_crate_does_not_tunnel_through_a_wall()
    {
        var world = MakeWorld(new Vec2(0f, 0f)); // zero gravity: pure horizontal flight
        MakeGround(world);
        MakeWall(world);
        var crate = MakeBox(world, new Vec2(-5f, 0.5f), 0.5f, 0.5f);
        crate.LinearVelocity = new Vec2(100f, 0f);

        float maxX = float.NegativeInfinity;
        for (int i = 0; i < 120; i++)
        {
            world.Step(world.FixedTimeStep);
            maxX = System.Math.Max(maxX, crate.Position.X);
        }

        Assert.True(maxX < 9.2f, $"crate penetrated/passed the wall face: maxX = {maxX:F3}");
        Assert.InRange(crate.Position.X, 8.8f, 9.05f);
    }

    // Catches: a fast fall steps clean over a 0.2 m platform (1.33 m/step vs
    // 1.0 m crate + 0.2 m platform) and lands on the ground instead of on top.
    // Hand-derived: platform top y = 5.1, crate half height 0.5 → correct rest
    // centre is y ≈ 5.6.
    [Fact]
    public void Fast_fall_does_not_tunnel_through_a_thin_platform()
    {
        var world = MakeWorld(new Vec2(0f, -10f));
        MakeGround(world);
        var platform = world.CreateBody(BodyType.Static);
        platform.SetTransform(new Vec2(0f, 5f), 0f);
        platform.CreateFixture(BoxShape.Create(new Vec2(3f, 0.1f))); // y 4.9..5.1

        var crate = MakeBox(world, new Vec2(0f, 20f), 0.5f, 0.5f);
        crate.LinearVelocity = new Vec2(0f, -80f);

        for (int i = 0; i < 240; i++) world.Step(world.FixedTimeStep);

        Assert.InRange(crate.Position.Y, 5.5f, 5.75f);
        Assert.InRange(crate.Position.X, -0.2f, 0.2f);
    }

    // Catches: the CCD clamp eating the approach velocity before the solver
    // sees it (no restitution bounce), or the body still tunneling at speed.
    // Hand-derived: restitution 0.8 mixed (max) → bounce at ≈ -80 m/s, so the
    // crate must end up well left of its start after 2 s; it must never pass
    // the wall face at x = 9.5.
    [Fact]
    public void High_speed_bounce_preserves_restitution()
    {
        var world = MakeWorld(new Vec2(0f, 0f));
        var wall = world.CreateBody(BodyType.Static);
        wall.SetTransform(new Vec2(10f, 2f), 0f);
        wall.CreateFixture(BoxShape.Create(new Vec2(0.5f, 2f)),
            new FixtureDef { Restitution = 0.8f });
        var crate = MakeBox(world, new Vec2(-5f, 0.5f), 0.5f, 0.5f,
            new FixtureDef { Restitution = 0.8f });
        crate.LinearVelocity = new Vec2(100f, 0f);

        float maxX = float.NegativeInfinity;
        for (int i = 0; i < 120; i++)
        {
            world.Step(world.FixedTimeStep);
            maxX = System.Math.Max(maxX, crate.Position.X);
        }

        Assert.True(maxX < 9.2f, $"crate passed the wall face: maxX = {maxX:F3}");
        Assert.True(crate.Position.X < 0f,
            $"crate should have bounced away from the wall, x = {crate.Position.X:F3}");
    }

    // Catches: a high-speed drop tunneling through a settled stack (and then
    // through the 1 m ground), exploding the pyramid, or bodies escaping
    // sideways from solver over-impulses.
    [Fact]
    public void High_speed_drop_onto_crate_pyramid_is_stable()
    {
        var world = MakeWorld(new Vec2(0f, -10f));
        MakeGround(world, halfWidth: 30f);

        // 3-2-1 pyramid, 0.04 m gaps, settled before the drop.
        var pyramid = new List<Body>();
        pyramid.Add(MakeBox(world, new Vec2(-1.04f, 0.5f), 0.5f, 0.5f));
        pyramid.Add(MakeBox(world, new Vec2(0f, 0.5f), 0.5f, 0.5f));
        pyramid.Add(MakeBox(world, new Vec2(1.04f, 0.5f), 0.5f, 0.5f));
        pyramid.Add(MakeBox(world, new Vec2(-0.52f, 1.54f), 0.5f, 0.5f));
        pyramid.Add(MakeBox(world, new Vec2(0.52f, 1.54f), 0.5f, 0.5f));
        pyramid.Add(MakeBox(world, new Vec2(0f, 2.58f), 0.5f, 0.5f));
        for (int i = 0; i < 60; i++) world.Step(world.FixedTimeStep);

        var bullet = MakeBox(world, new Vec2(0f, 15f), 0.5f, 0.5f);
        bullet.LinearVelocity = new Vec2(0f, -80f);

        for (int i = 0; i < 300; i++) world.Step(world.FixedTimeStep);

        foreach (var body in pyramid.Concat(new[] { bullet }))
        {
            Assert.True(body.Position.Y > 0.4f,
                $"body id {body.Id} ended up under the ground: y = {body.Position.Y:F3}");
            Assert.True(System.Math.Abs(body.Position.X) < 8f,
                $"body id {body.Id} was launched sideways: x = {body.Position.X:F3}");
            Assert.True(body.Position.Y < 12f,
                $"body id {body.Id} flew upward: y = {body.Position.Y:F3}");
        }
    }

    // Guard (passes pre-CCD, must stay green): MouseGrab's MaxSpeed (20 m/s =
    // 0.33 m/step) crosses the default CCD threshold, so the sweep path is
    // exercised at moderate speed too — the crate must still rest at the wall
    // face (x ≈ 9.0), not deeper or past it.
    [Fact]
    public void MouseGrab_max_speed_body_is_stopped_by_a_wall()
    {
        var world = MakeWorld(new Vec2(0f, 0f));
        MakeGround(world);
        MakeWall(world);
        var crate = MakeBox(world, new Vec2(0f, 0.5f), 0.5f, 0.5f);
        crate.LinearVelocity = new Vec2(20f, 0f);

        for (int i = 0; i < 120; i++) world.Step(world.FixedTimeStep);

        Assert.InRange(crate.Position.X, 8.8f, 9.05f);
    }

    // Drift guard: below CcdMinSweepDistance the sweep must skip the body
    // entirely, so CcdEnabled true/false run the identical code path and must
    // not diverge. Hand-picked: a 2 m drop peaks at ~6.3 m/s (0.105 m/step),
    // comfortably under the 0.2 m/step threshold for the whole flight and the
    // landing/solve, so any difference is CCD-induced drift, not physics.
    [Fact]
    public void Sub_threshold_motion_is_identical_with_ccd_on_and_off()
    {
        static (float X, float Y) Run(bool ccdEnabled)
        {
            var world = MakeWorld(new Vec2(0f, -10f));
            world.CcdEnabled = ccdEnabled;
            MakeGround(world);
            var crate = MakeBox(world, new Vec2(0f, 2.5f), 0.5f, 0.5f);
            for (int i = 0; i < 180; i++) world.Step(world.FixedTimeStep);
            return (crate.Position.X, crate.Position.Y);
        }

        var on = Run(ccdEnabled: true);
        var off = Run(ccdEnabled: false);

        // Sanity: the crate actually fell and landed (not a vacuous pass).
        Assert.InRange(on.Y, 0.4f, 0.6f);

        // Drift guard: identical sub-threshold trajectory either way.
        Assert.Equal(off.X, on.X, 5);
        Assert.Equal(off.Y, on.Y, 5);
    }
}