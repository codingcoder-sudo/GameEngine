using OpenTK.Mathematics;
using Physics2D;
using Physics2D.Math;
using Xunit;

namespace Game2D.Tests;

/// <summary>
/// M4c3: the pure builder that turns a physics <see cref="DebugDrawData"/> sink
/// into screen-space segments for the GL debug renderer. Headless — the GL
/// submission itself stays thin and untested here.
/// </summary>
public class DebugDrawGeometryTests
{
    // 960x540 viewport, 32 px/m, centered on the world origin:
    // world (x, y) -> screen (480 + 32x, 270 - 32y).
    private static Camera DefaultCamera() => new()
    {
        Position = new Vec2(0f, 0f),
        ViewportWidth = 960,
        ViewportHeight = 540,
        PixelsPerMeter = 32f,
        Zoom = 1f,
    };

    [Fact]
    public void Empty_data_produces_no_segments()
    {
        var segments = DebugDrawGeometry.Build(new DebugDrawData(), DefaultCamera());
        Assert.Empty(segments);
    }

    [Fact]
    public void Polygon_becomes_a_closed_loop_of_screen_segments()
    {
        var data = new DebugDrawData();
        data.Polygons.Add(new DebugPolygon(new Vec2[]
        {
            new(1f, 0f), new(0f, 1f), new(-1f, 0f),
        }));

        var segments = DebugDrawGeometry.Build(data, DefaultCamera());

        // 3 vertices -> 3 edges, including the closing edge back to the first.
        Assert.Equal(3, segments.Count);

        // Edge 0: world (1,0) -> (0,1) becomes screen (512,270) -> (480,238).
        Assert.Equal(512f, segments[0].Start.X, 3);
        Assert.Equal(270f, segments[0].Start.Y, 3);
        Assert.Equal(480f, segments[0].End.X, 3);
        Assert.Equal(238f, segments[0].End.Y, 3);

        // Closing edge: last vertex (-1,0) -> first vertex (1,0).
        Assert.Equal(448f, segments[2].Start.X, 3);
        Assert.Equal(270f, segments[2].Start.Y, 3);
        Assert.Equal(512f, segments[2].End.X, 3);
        Assert.Equal(270f, segments[2].End.Y, 3);

        Assert.All(segments, s => Assert.Equal(DebugDrawColors.Polygon, s.Color));
    }

    [Fact]
    public void Circle_is_tessellated_into_a_closed_screen_loop()
    {
        var data = new DebugDrawData();
        data.Circles.Add(new DebugCircle(new Vec2(0f, 0f), 1f));

        var segments = DebugDrawGeometry.Build(data, DefaultCamera(), circleSegments: 8);

        Assert.Equal(8, segments.Count);

        // Angle 0 point: world (1, 0) -> screen (512, 270).
        Assert.Equal(512f, segments[0].Start.X, 3);
        Assert.Equal(270f, segments[0].Start.Y, 3);

        // Angle 90deg point (i=2): world (0, 1) -> screen (480, 238).
        Assert.Equal(480f, segments[2].Start.X, 3);
        Assert.Equal(238f, segments[2].Start.Y, 3);

        // The loop closes: last edge ends where the first begins.
        Assert.Equal(segments[0].Start.X, segments[7].End.X, 3);
        Assert.Equal(segments[0].Start.Y, segments[7].End.Y, 3);

        Assert.All(segments, s => Assert.Equal(DebugDrawColors.Circle, s.Color));
    }

    [Fact]
    public void Line_categories_pass_through_with_their_colors()
    {
        var data = new DebugDrawData();
        data.Transforms.Add(new DebugLine(new Vec2(0f, 0f), new Vec2(1f, 0f)));
        data.Contacts.Add(new DebugLine(new Vec2(0f, 0f), new Vec2(0f, 1f)));
        data.Joints.Add(new DebugLine(new Vec2(0f, 0f), new Vec2(1f, 1f)));

        var segments = DebugDrawGeometry.Build(data, DefaultCamera());

        Assert.Equal(3, segments.Count);

        Assert.Equal(480f, segments[0].Start.X, 3);
        Assert.Equal(512f, segments[0].End.X, 3);
        Assert.Equal(DebugDrawColors.Transform, segments[0].Color);

        Assert.Equal(238f, segments[1].End.Y, 3);
        Assert.Equal(DebugDrawColors.Contact, segments[1].Color);

        Assert.Equal(512f, segments[2].End.X, 3);
        Assert.Equal(238f, segments[2].End.Y, 3);
        Assert.Equal(DebugDrawColors.Joint, segments[2].Color);
    }

    [Fact]
    public void Camera_position_and_zoom_are_honored()
    {
        var camera = new Camera
        {
            Position = new Vec2(2f, 1f),
            Zoom = 2f,
            ViewportWidth = 960,
            ViewportHeight = 540,
            PixelsPerMeter = 32f,
        };

        var data = new DebugDrawData();
        data.Transforms.Add(new DebugLine(new Vec2(2f, 1f), new Vec2(3f, 1f)));

        var segments = DebugDrawGeometry.Build(data, camera);

        // Camera center maps to the viewport center; scale is now 64 px/m.
        Assert.Equal(480f, segments[0].Start.X, 3);
        Assert.Equal(270f, segments[0].Start.Y, 3);
        Assert.Equal(544f, segments[0].End.X, 3);
        Assert.Equal(270f, segments[0].End.Y, 3);
    }

    [Fact]
    public void Category_colors_are_distinct_and_opaque()
    {
        Vector4[] colors =
        {
            DebugDrawColors.Polygon, DebugDrawColors.Circle, DebugDrawColors.Transform,
            DebugDrawColors.Contact, DebugDrawColors.Joint,
        };

        for (int i = 0; i < colors.Length; i++)
        {
            Assert.Equal(1f, colors[i].W);
            for (int j = i + 1; j < colors.Length; j++)
                Assert.NotEqual(colors[i], colors[j]);
        }
    }

    [Fact]
    public void Build_rejects_nulls_and_degenerate_segment_counts()
    {
        Assert.Throws<ArgumentNullException>(() => DebugDrawGeometry.Build(null!, DefaultCamera()));
        Assert.Throws<ArgumentNullException>(() => DebugDrawGeometry.Build(new DebugDrawData(), null!));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => DebugDrawGeometry.Build(new DebugDrawData(), DefaultCamera(), circleSegments: 2));
    }
}