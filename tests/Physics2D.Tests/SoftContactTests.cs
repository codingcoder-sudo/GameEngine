using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

/// <summary>
/// Behavior tests for the M4e2 TGS soft contact solver: sub-stepped soft
/// (spring-damper) contact constraints replacing the Baumgarte bias, with
/// warm starting on every sub-step. See DESIGN.md "M4e2".
/// </summary>
public class SoftContactTests
{
    private static World MakeWorld() => new() { Gravity = new Vec2(0, -10f) };

    private static Body MakeGround(World world)
    {
        var ground = world.CreateBody(BodyType.Static);
        ground.SetTransform(new Vec2(0, -0.5f), 0f);
        ground.CreateFixture(BoxShape.Create(new Vec2(20f, 0.5f)));
        return ground;
    }

    private static Body MakeBox(World world, Vec2 position, FixtureDef? def = null,
        bool fixedRotation = false)
    {
        var body = world.CreateBody(BodyType.Dynamic);
        body.SetTransform(position, 0f);
        body.CreateFixture(BoxShape.Create(new Vec2(0.25f, 0.25f)), def ?? new FixtureDef());
        if (fixedRotation) body.FixedRotation = true;
        return body;
    }

    [Fact]
    public void TenBoxStack_Settles_Without_Jitter_Or_Deep_Penetration()
    {
        var world = MakeWorld();
        MakeGround(world);

        var boxes = new List<Body>();
        for (int i = 0; i < 10; i++)
            boxes.Add(MakeBox(world, new Vec2(0, 0.25f + i * 0.5f), fixedRotation: true));

        for (int i = 0; i < 180; i++) world.Step(world.FixedTimeStep);

        foreach (var box in boxes)
        {
            Assert.False(float.IsNaN(box.Position.Y), "stack produced NaN");
            Assert.True(box.Position.Y > 0.1f, $"box fell through the stack: Y={box.Position.Y}");
            Assert.True(box.LinearVelocity.LengthSquared() < 0.02f * 0.02f,
                $"stack jitter: |v|={box.LinearVelocity.Length()}");
        }

        // Geometric penetration on an axis-aligned, fixed-rotation stack:
        // neighbour overlap plus the bottom box vs the ground (top at y=0).
        float maxPenetration = 0f;
        maxPenetration = MathF.Max(maxPenetration, -(boxes[0].Position.Y - 0.25f));
        for (int i = 1; i < boxes.Count; i++)
        {
            float gap = (boxes[i].Position.Y - 0.25f) - (boxes[i - 1].Position.Y + 0.25f);
            maxPenetration = MathF.Max(maxPenetration, -gap);
        }

        Assert.True(maxPenetration < 0.005f,
            $"stack penetration {maxPenetration:F4} m exceeds the soft-contact budget");
    }

    [Fact]
    public void SupportRemoval_DoesNotPopTheBoxUpward()
    {
        var world = MakeWorld();
        var platform = world.CreateBody(BodyType.Static);
        platform.SetTransform(new Vec2(0, -0.5f), 0f);
        platform.CreateFixture(BoxShape.Create(new Vec2(4f, 0.5f)));

        var box = MakeBox(world, new Vec2(0, 0.25f));

        // Settle for fewer steps than TimeToSleep (0.5 s = 30 steps) so the
        // box is still awake when the platform is destroyed: DestroyBody does
        // not wake bodies resting on it, and a sleeping box would never fall.
        for (int i = 0; i < 20; i++) world.Step(world.FixedTimeStep);

        Assert.True(box.LinearVelocity.LengthSquared() < 0.01f, "box should be at rest");

        world.DestroyBody(platform);

        // First step after removal: free fall only — no upward velocity spike.
        world.Step(world.FixedTimeStep);
        Assert.True(box.LinearVelocity.Y <= 0f, $"pop: vy={box.LinearVelocity.Y}");

        float yBefore = box.Position.Y;
        world.Step(world.FixedTimeStep);
        Assert.True(box.Position.Y < yBefore, "box should keep falling after support removal");
    }

    [Fact]
    public void Restitution_BounceHeight_Preserved()
    {
        var world = MakeWorld();
        MakeGround(world);

        // Dropped from 2 m (bottom 1.75 m above the ground): impact speed
        // ~6 m/s, well above the restitution threshold. Ideal first apex with
        // e = 0.5 is e^2 * drop = 0.25 * 1.75 ~ 0.44 m above the rest height.
        var box = MakeBox(world, new Vec2(0, 2f),
            new FixtureDef { Restitution = 0.5f }, fixedRotation: true);

        bool bounced = false;
        float peak = 0f;
        float vyPrev = box.LinearVelocity.Y;
        for (int i = 0; i < 240; i++)
        {
            world.Step(world.FixedTimeStep);

            float vy = box.LinearVelocity.Y;
            if (vyPrev < -1f && vy > 0f) bounced = true;
            if (bounced) peak = MathF.Max(peak, box.Position.Y);
            vyPrev = vy;
        }

        Assert.True(bounced, "box never bounced");
        Assert.InRange(peak, 0.5f, 0.9f);
    }

    [Fact]
    public void RestingPenetration_IsSubMillimetre()
    {
        var world = MakeWorld();
        MakeGround(world);
        var box = MakeBox(world, new Vec2(0, 1f), fixedRotation: true);

        for (int i = 0; i < 180; i++) world.Step(world.FixedTimeStep);

        // Ground top is y = 0; the box bottom sits at Position.Y - 0.25.
        float penetration = 0.25f - box.Position.Y;
        Assert.True(penetration < 0.001f, $"resting penetration {penetration:F4} m");
        Assert.True(box.Position.Y > 0.2f, "box is not resting on the ground");
    }

    [Fact]
    public void SubStepCount_One_IsStill_Stable()
    {
        var world = MakeWorld();
        world.SubStepCount = 0;
        Assert.Equal(1, world.SubStepCount); // setter clamps to at least 1

        world.SubStepCount = 1;
        MakeGround(world);

        var boxes = new List<Body>();
        for (int i = 0; i < 3; i++)
            boxes.Add(MakeBox(world, new Vec2(0, 0.25f + i * 0.5f), fixedRotation: true));

        for (int i = 0; i < 180; i++) world.Step(world.FixedTimeStep);

        foreach (var box in boxes)
        {
            Assert.False(float.IsNaN(box.Position.Y), "single sub-step produced NaN");
            Assert.True(box.Position.Y > -0.5f, $"box fell through: Y={box.Position.Y}");
        }
    }

    [Fact]
    public void ContactHertz_RejectsNonPositive()
    {
        var world = MakeWorld();

        Assert.Equal(30f, world.ContactHertz, 5);
        Assert.Equal(10f, world.ContactDampingRatio, 5);
        Assert.Equal(4, world.SubStepCount);

        Assert.Throws<ArgumentOutOfRangeException>(() => world.ContactHertz = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => world.ContactHertz = -1f);
        Assert.Equal(30f, world.ContactHertz, 5); // unchanged after rejection

        world.ContactHertz = 60f;
        Assert.Equal(60f, world.ContactHertz, 5);
    }
}