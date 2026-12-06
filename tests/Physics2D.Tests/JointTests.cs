using Physics2D.Joints;
using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

/// <summary>
/// Joint constraint tests: distance/revolute/prismatic joints hold their
/// constraints under the sequential-impulse solver, motors drive the right
/// degree of freedom, and lifecycle (destroy joint/body) stays clean.
/// </summary>
public class JointTests
{
    private static Body MakeBox(World world, Vec2 position, BodyType type = BodyType.Dynamic)
    {
        var body = world.CreateBody(type);
        body.SetTransform(position, 0f);
        body.CreateFixture(BoxShape.Create(new Vec2(0.5f, 0.5f)));
        return body;
    }

    private static void StepN(World world, int steps)
    {
        for (int i = 0; i < steps; i++) world.Step(world.FixedTimeStep);
    }

    // --- Distance joint ---

    [Fact]
    public void DistanceJoint_pulls_two_free_bodies_to_target_length()
    {
        var world = new World { Gravity = Vec2.Zero };
        var a = MakeBox(world, new Vec2(0, 0));
        var b = MakeBox(world, new Vec2(6, 0));

        world.CreateJoint(new DistanceJointDef
        {
            BodyA = a,
            BodyB = b,
            AnchorA = new Vec2(0, 0),
            AnchorB = new Vec2(6, 0),
            Length = 2f,
        });

        StepN(world, 300); // 5 seconds to settle

        float dist = Vec2.Distance(a.Position, b.Position);
        Assert.InRange(dist, 1.85f, 2.15f);

        // Equal masses: center of mass stays at x = 3.
        float com = (a.Position.X + b.Position.X) * 0.5f;
        Assert.InRange(com, 2.85f, 3.15f);
    }

    [Fact]
    public void DistanceJoint_with_static_anchor_holds_dynamic_body()
    {
        var world = new World { Gravity = Vec2.Zero };
        var anchor = MakeBox(world, Vec2.Zero, BodyType.Static);
        var body = MakeBox(world, new Vec2(4, 0));

        world.CreateJoint(new DistanceJointDef
        {
            BodyA = anchor,
            BodyB = body,
            AnchorA = Vec2.Zero,
            AnchorB = new Vec2(4, 0),
            Length = 2f,
        });

        StepN(world, 300);

        Assert.InRange(body.Position.X, 1.85f, 2.15f);
        Assert.Equal(Vec2.Zero, anchor.Position); // static never moves
    }

    [Fact]
    public void DistanceJoint_pendulum_keeps_radius_under_gravity()
    {
        var world = new World(); // gravity on
        var anchor = MakeBox(world, new Vec2(0, 5), BodyType.Static);
        var bob = MakeBox(world, new Vec2(2, 5)); // horizontal, radius 2

        world.CreateJoint(new DistanceJointDef
        {
            BodyA = anchor,
            BodyB = bob,
            AnchorA = new Vec2(0, 5),
            AnchorB = new Vec2(2, 5),
            Length = 2f,
        });

        float minY = bob.Position.Y;
        for (int i = 0; i < 240; i++) // 4 seconds
        {
            world.Step(world.FixedTimeStep);
            minY = MathF.Min(minY, bob.Position.Y);

            float radius = Vec2.Distance(bob.Position, new Vec2(0, 5));
            Assert.InRange(radius, 1.8f, 2.25f); // rope length held throughout
        }

        Assert.True(minY < 4f, $"bob should have swung down, min y = {minY}");
        Assert.Equal(new Vec2(0, 5), anchor.Position);
    }

    // --- Revolute joint ---

    [Fact]
    public void RevoluteJoint_pins_anchor_and_lets_body_orbit()
    {
        var world = new World { Gravity = Vec2.Zero };
        var anchor = MakeBox(world, Vec2.Zero, BodyType.Static);
        var body = MakeBox(world, new Vec2(1, 0));
        body.AngularVelocity = 3f; // initial spin about the pin

        // Shared world anchor at the origin: the body's center orbits at radius 1.
        world.CreateJoint(new RevoluteJointDef
        {
            BodyA = anchor,
            BodyB = body,
            AnchorA = Vec2.Zero,
            AnchorB = Vec2.Zero,
        });

        StepN(world, 120); // 2 seconds

        // Orbit radius preserved around the anchor.
        float radius = Vec2.Distance(body.Position, Vec2.Zero);
        Assert.InRange(radius, 0.85f, 1.15f);
        // The body actually moved (orbiting, not stuck).
        Assert.True(body.Position.Length() > 0.5f);
        Assert.True(MathF.Abs(body.Angle) > 0.5f); // it rotated
    }

    [Fact]
    public void RevoluteJoint_motor_drives_relative_rotation()
    {
        var world = new World { Gravity = Vec2.Zero };
        var anchor = MakeBox(world, Vec2.Zero, BodyType.Static);
        var body = MakeBox(world, new Vec2(1, 0));

        world.CreateJoint(new RevoluteJointDef
        {
            BodyA = anchor,
            BodyB = body,
            AnchorA = Vec2.Zero,
            AnchorB = Vec2.Zero,
            EnableMotor = true,
            MotorSpeed = 2f, // rad/s
            MaxMotorTorque = 1000f,
        });

        StepN(world, 120); // 2 seconds at ~2 rad/s

        float relAngle = body.Angle - anchor.Angle;
        Assert.InRange(relAngle, 3.4f, 4.6f); // ~4 rad, allowing motor ramp-up
    }

    [Fact]
    public void RevoluteJoint_without_motor_does_not_drive_rotation()
    {
        var world = new World { Gravity = Vec2.Zero };
        var anchor = MakeBox(world, Vec2.Zero, BodyType.Static);
        var body = MakeBox(world, new Vec2(1, 0));

        world.CreateJoint(new RevoluteJointDef
        {
            BodyA = anchor,
            BodyB = body,
            AnchorA = Vec2.Zero,
            AnchorB = Vec2.Zero,
        });

        StepN(world, 120);

        Assert.InRange(body.Angle, -0.1f, 0.1f);
        Assert.InRange(body.Position.X, 0.85f, 1.15f);
    }

    // --- Prismatic joint ---

    [Fact]
    public void PrismaticJoint_slides_along_axis_and_ignores_other_motion()
    {
        var world = new World { Gravity = Vec2.Zero };
        var anchor = MakeBox(world, Vec2.Zero, BodyType.Static);
        var body = MakeBox(world, new Vec2(0, 0));
        // Give it velocity/rotation that the joint must cancel except along +X.
        body.LinearVelocity = new Vec2(5, 3);
        body.AngularVelocity = 2f;

        world.CreateJoint(new PrismaticJointDef
        {
            BodyA = anchor,
            BodyB = body,
            AnchorA = Vec2.Zero,
            AnchorB = Vec2.Zero,
            Axis = Vec2.UnitX,
        });

        StepN(world, 120); // 2 seconds

        Assert.InRange(body.Position.Y, -0.1f, 0.1f); // no perpendicular drift
        Assert.InRange(body.Angle, -0.15f, 0.15f);    // rotation locked
        Assert.True(body.Position.X > 3f, $"should have slid along +X, x = {body.Position.X}");
    }

    [Fact]
    public void PrismaticJoint_motor_pushes_along_axis()
    {
        var world = new World { Gravity = Vec2.Zero };
        var anchor = MakeBox(world, Vec2.Zero, BodyType.Static);
        var body = MakeBox(world, new Vec2(0, 0));

        world.CreateJoint(new PrismaticJointDef
        {
            BodyA = anchor,
            BodyB = body,
            AnchorA = Vec2.Zero,
            AnchorB = Vec2.Zero,
            Axis = Vec2.UnitX,
            EnableMotor = true,
            MotorSpeed = 3f, // m/s along the axis
            MaxMotorForce = 1000f,
        });

        StepN(world, 120); // 2 seconds

        Assert.InRange(body.LinearVelocity.X, 2.4f, 3.3f); // approaching motor speed
        Assert.InRange(body.Position.Y, -0.1f, 0.1f);
        Assert.InRange(body.Angle, -0.15f, 0.15f);
    }

    // --- Lifecycle ---

    [Fact]
    public void DestroyJoint_releases_the_constraint()
    {
        var world = new World(); // gravity on
        var a = MakeBox(world, new Vec2(0, 5));
        var b = MakeBox(world, new Vec2(3, 5));

        var joint = world.CreateJoint(new DistanceJointDef
        {
            BodyA = a,
            BodyB = b,
            AnchorA = new Vec2(0, 5),
            AnchorB = new Vec2(3, 5),
            Length = 3f,
        });

        StepN(world, 30);
        float distBefore = Vec2.Distance(a.Position, b.Position);
        Assert.InRange(distBefore, 2.7f, 3.3f); // held while jointed

        world.DestroyJoint(joint);
        StepN(world, 30);

        // Freed: both bodies fall under gravity independently.
        Assert.True(a.Position.Y < 5f - 1f);
        Assert.True(b.Position.Y < 5f - 1f);
    }

    [Fact]
    public void DestroyBody_removes_attached_joints()
    {
        var world = new World { Gravity = Vec2.Zero };
        var a = MakeBox(world, Vec2.Zero);
        var b = MakeBox(world, new Vec2(2, 0));

        world.CreateJoint(new DistanceJointDef
        {
            BodyA = a,
            BodyB = b,
            AnchorA = Vec2.Zero,
            AnchorB = new Vec2(2, 0),
            Length = 2f,
        });

        world.DestroyBody(a);
        StepN(world, 60); // must not throw; b just coasts

        Assert.Equal(Vec2.Zero, b.LinearVelocity); // no joint forces acting on b anymore
    }

    [Fact]
    public void CreateJoint_rejects_invalid_bodies()
    {
        var world = new World();
        var a = MakeBox(world, Vec2.Zero);
        var outsider = MakeBox(world, new Vec2(9, 9));
        world.DestroyBody(outsider); // remove from world but object still exists

        var def = new DistanceJointDef
        {
            BodyA = a,
            BodyB = a,
            AnchorA = Vec2.Zero,
            AnchorB = Vec2.Zero,
        };
        Assert.Throws<InvalidOperationException>(() => world.CreateJoint(def));

        def.BodyB = outsider;
        Assert.Throws<InvalidOperationException>(() => world.CreateJoint(def));
    }

    // --- motor vs sleeping ---
    // A motor enabled at runtime must not be a no-op against a sleeping body:
    // the world wakes the dynamic bodies of any motor-on joint.

    [Fact]
    public void Enabling_revolute_motor_at_runtime_wakes_sleeping_body()
    {
        var world = new World { Gravity = Vec2.Zero };
        var anchor = MakeBox(world, new Vec2(-1, 0), BodyType.Static);
        var plank = MakeBox(world, new Vec2(1, 0));

        // Joint created without the motor: the plank stays at rest (zero
        // gravity) and falls asleep. Anchors coincide at the world origin.
        var joint = world.CreateJoint(new RevoluteJointDef
        {
            BodyA = anchor,
            BodyB = plank,
            AnchorA = new Vec2(1, 0),  // world (0, 0)
            AnchorB = new Vec2(-1, 0), // world (0, 0)
            MotorSpeed = 2f,           // rad/s, applied when the motor is enabled
        });
        StepN(world, 120);
        Assert.True(plank.IsSleeping);

        // Game logic enables the motor later (common pattern).
        ((RevoluteJoint)joint).EnableMotor = true;
        StepN(world, 10);

        Assert.False(plank.IsSleeping, "motor must wake the sleeping body");
        Assert.InRange(plank.AngularVelocity, 1.2f, 2.4f); // driven toward motor speed
    }

    [Fact]
    public void Enabling_prismatic_motor_at_runtime_wakes_sleeping_body()
    {
        var world = new World { Gravity = Vec2.Zero };
        var anchor = MakeBox(world, Vec2.Zero, BodyType.Static);
        var slider = MakeBox(world, Vec2.Zero);

        var joint = world.CreateJoint(new PrismaticJointDef
        {
            BodyA = anchor,
            BodyB = slider,
            AnchorA = Vec2.Zero,
            AnchorB = Vec2.Zero,
            Axis = Vec2.UnitX,
            MotorSpeed = 3f, // m/s along the axis
        });
        StepN(world, 120);
        Assert.True(slider.IsSleeping);

        ((PrismaticJoint)joint).EnableMotor = true;
        StepN(world, 10);

        Assert.False(slider.IsSleeping, "motor must wake the sleeping body");
        Assert.InRange(slider.LinearVelocity.X, 2.0f, 3.5f); // driven toward motor speed
    }

    [Fact]
    public void Joint_with_motor_off_does_not_wake_sleeping_body()
    {
        var world = new World { Gravity = Vec2.Zero };
        var anchor = MakeBox(world, new Vec2(-1, 0), BodyType.Static);
        var plank = MakeBox(world, new Vec2(1, 0));

        world.CreateJoint(new RevoluteJointDef
        {
            BodyA = anchor,
            BodyB = plank,
            AnchorA = new Vec2(1, 0),
            AnchorB = new Vec2(-1, 0),
            MotorSpeed = 2f,
            // EnableMotor stays false
        });
        StepN(world, 120);
        Assert.True(plank.IsSleeping);

        StepN(world, 60); // passive joint between static + sleeping body: dormant

        Assert.True(plank.IsSleeping, "a passive joint must not wake a sleeping body");
        Assert.Equal(0f, plank.AngularVelocity, 5);
    }
}