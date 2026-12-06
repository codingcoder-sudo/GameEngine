using Physics2D.Joints;
using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

/// <summary>
/// Debug drawing sink: when DebugDrawEnabled, Step fills World.DebugDraw with
/// world-space primitives (fixture outlines, origin crosses, contact normals,
/// joint anchor lines) for the game layer to render. When disabled, the sink
/// is kept empty.
/// </summary>
public class DebugDrawTests
{
    private const float Dt = 1f / 60f;

    private static Body MakeBox(World world, Vec2 position, BodyType type = BodyType.Dynamic)
    {
        var body = world.CreateBody(type);
        body.SetTransform(position, 0f);
        body.CreateFixture(BoxShape.Create(new Vec2(0.5f, 0.5f)));
        return body;
    }

    [Fact]
    public void Sink_is_empty_while_disabled()
    {
        var world = new World();
        MakeBox(world, Vec2.Zero);

        world.Step(Dt);

        Assert.Empty(world.DebugDraw.Polygons);
        Assert.Empty(world.DebugDraw.Circles);
        Assert.Empty(world.DebugDraw.Transforms);
        Assert.Empty(world.DebugDraw.Contacts);
        Assert.Empty(world.DebugDraw.Joints);
    }

    [Fact]
    public void Enabling_fills_polygon_outlines_and_origin_crosses()
    {
        var world = new World();
        var box = MakeBox(world, new Vec2(2, 3));
        world.DebugDrawEnabled = true;

        world.Step(Dt);

        // The sink is populated at the end of Step, so compare against the
        // body's final transform: corners = body transform * local corners.
        var t = box.GetTransform();
        var poly = Assert.Single(world.DebugDraw.Polygons);
        Assert.Equal(4, poly.Vertices.Count);
        foreach (var local in new[]
                 {
                     new Vec2(-0.5f, -0.5f), new Vec2(0.5f, -0.5f),
                     new Vec2(0.5f, 0.5f), new Vec2(-0.5f, 0.5f),
                 })
        {
            Vec2 expected = t.ToWorld(local);
            Assert.Contains(poly.Vertices, v =>
                MathF.Abs(v.X - expected.X) < 1e-3f && MathF.Abs(v.Y - expected.Y) < 1e-3f);
        }

        // Dynamic body: two cross lines centered on the body position.
        Assert.Equal(2, world.DebugDraw.Transforms.Count);
        foreach (var line in world.DebugDraw.Transforms)
        {
            AssertVec.Equal(box.Position, (line.Start + line.End) * 0.5f, 3);
            Assert.Equal(0.1f, Vec2.Distance(line.Start, line.End) * 0.5f, 3);
        }
    }

    [Fact]
    public void Static_bodies_get_outlines_but_no_origin_cross()
    {
        var world = new World();
        MakeBox(world, Vec2.Zero, BodyType.Static);
        world.DebugDrawEnabled = true;

        world.Step(Dt);

        Assert.Single(world.DebugDraw.Polygons);
        Assert.Empty(world.DebugDraw.Transforms);
    }

    [Fact]
    public void Circle_fixtures_are_reported_as_circles()
    {
        var world = new World();
        var body = world.CreateBody(BodyType.Static);
        body.SetTransform(new Vec2(1, 2), 0f);
        body.CreateFixture(new CircleShape(0.75f));
        world.DebugDrawEnabled = true;

        world.Step(Dt);

        var circle = Assert.Single(world.DebugDraw.Circles);
        AssertVec.Equal(new Vec2(1, 2), circle.Center, 3);
        Assert.Equal(0.75f, circle.Radius, 4);
        Assert.Empty(world.DebugDraw.Polygons);
    }

    [Fact]
    public void Sensor_fixtures_still_get_outlines()
    {
        var world = new World();
        var body = world.CreateBody(BodyType.Static);
        body.SetTransform(Vec2.Zero, 0f);
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1)), new FixtureDef { IsSensor = true });
        world.DebugDrawEnabled = true;

        world.Step(Dt);

        Assert.Single(world.DebugDraw.Polygons);
    }

    [Fact]
    public void Disabled_bodies_are_skipped()
    {
        var world = new World();
        var body = MakeBox(world, Vec2.Zero);
        body.Enabled = false;
        world.DebugDrawEnabled = true;

        world.Step(Dt);

        Assert.Empty(world.DebugDraw.Polygons);
        Assert.Empty(world.DebugDraw.Transforms);
    }

    [Fact]
    public void Resting_contact_produces_short_segments_along_the_normal()
    {
        var world = new World();
        MakeBox(world, new Vec2(0, -0.5f), BodyType.Static);   // ground, top at y = 0
        MakeBox(world, new Vec2(0, 0.45f));                    // 0.5 deep: penetrates 0.05
        world.DebugDrawEnabled = true;

        world.Step(Dt);

        var contacts = world.DebugDraw.Contacts;
        Assert.NotEmpty(contacts);
        foreach (var line in contacts)
        {
            // Ground was created first, so it is BodyA; the normal points A -> B (up).
            Assert.True(line.End.Y > line.Start.Y, "contact segment must point up along the normal");
            Assert.Equal(0.2f, Vec2.Distance(line.Start, line.End), 3);
            // The anchor sits at the interface between the two boxes.
            Assert.InRange(line.Start.Y, -0.1f, 0.15f);
        }
    }

    [Fact]
    public void Joints_are_drawn_between_their_world_anchors()
    {
        var world = new World { Gravity = Vec2.Zero }; // keep anchors exact for one step
        var a = MakeBox(world, Vec2.Zero, BodyType.Static);
        var b = MakeBox(world, new Vec2(2, 0));
        world.CreateJoint(new DistanceJointDef
        {
            BodyA = a,
            BodyB = b,
            AnchorA = new Vec2(0, 0),
            AnchorB = new Vec2(2, 0),
            Length = 2f,
        });
        world.DebugDrawEnabled = true;

        world.Step(Dt);

        var line = Assert.Single(world.DebugDraw.Joints);
        AssertVec.Equal(new Vec2(0, 0), line.Start, 3);
        AssertVec.Equal(new Vec2(2, 0), line.End, 3);
    }

    [Fact]
    public void Disabling_at_runtime_clears_the_sink()
    {
        var world = new World();
        MakeBox(world, Vec2.Zero);
        world.DebugDrawEnabled = true;

        world.Step(Dt);
        Assert.NotEmpty(world.DebugDraw.Polygons);

        world.DebugDrawEnabled = false;
        world.Step(Dt);
        Assert.Empty(world.DebugDraw.Polygons);
        Assert.Empty(world.DebugDraw.Transforms);
    }
}