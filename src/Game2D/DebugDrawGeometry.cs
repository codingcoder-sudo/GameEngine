using OpenTK.Mathematics;
using Physics2D;
using Physics2D.Math;

namespace Game2D;

/// <summary>
/// One screen-space debug line segment with its color baked in (pixels,
/// Y-down — the same space <see cref="Camera.WorldToScreen"/> outputs).
/// </summary>
public readonly struct DebugSegment
{
    /// <summary>Screen-space start point (pixels, Y-down).</summary>
    public Vec2 Start { get; }

    /// <summary>Screen-space end point (pixels, Y-down).</summary>
    public Vec2 End { get; }

    /// <summary>Line color (RGBA).</summary>
    public Vector4 Color { get; }

    public DebugSegment(Vec2 start, Vec2 end, Vector4 color)
    {
        Start = start;
        End = end;
        Color = color;
    }
}

/// <summary>
/// Pure builder converting a physics <see cref="DebugDrawData"/> sink into
/// screen-space <see cref="DebugSegment"/>s for the GL debug renderer.
/// Polygons and circles become closed loops of segments; transform, contact,
/// and joint lines pass through one-to-one. Each category gets its color from
/// <see cref="DebugDrawColors"/>. Deterministic float math, no GL — unit-testable
/// headless; <see cref="Graphics.DebugDrawRenderer"/> consumes the result.
/// </summary>
public static class DebugDrawGeometry
{
    /// <summary>Tessellation resolution used for circles when not specified.</summary>
    public const int DefaultCircleSegments = 24;

    /// <summary>
    /// Builds all debug segments. <paramref name="data"/> is read after
    /// <c>World.Step</c> (the sink is rebuilt every step). Throws on null
    /// inputs or a circle segment count below 3.
    /// </summary>
    public static List<DebugSegment> Build(
        DebugDrawData data,
        Camera camera,
        int circleSegments = DefaultCircleSegments)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        if (camera is null) throw new ArgumentNullException(nameof(camera));
        if (circleSegments < 3)
            throw new ArgumentOutOfRangeException(nameof(circleSegments), "A circle needs at least 3 segments.");

        var result = new List<DebugSegment>();

        foreach (DebugPolygon polygon in data.Polygons)
            AddClosedLoop(result, polygon.Vertices, camera, DebugDrawColors.Polygon);

        foreach (DebugCircle circle in data.Circles)
            AddClosedLoop(
                result,
                RenderMath.CircleOutline(circle.Center, circle.Radius, circleSegments),
                camera,
                DebugDrawColors.Circle);

        AddLines(result, data.Transforms, camera, DebugDrawColors.Transform);
        AddLines(result, data.Contacts, camera, DebugDrawColors.Contact);
        AddLines(result, data.Joints, camera, DebugDrawColors.Joint);

        return result;
    }

    private static void AddClosedLoop(
        List<DebugSegment> result,
        IReadOnlyList<Vec2> worldPoints,
        Camera camera,
        Vector4 color)
    {
        int count = worldPoints.Count;
        for (int i = 0; i < count; i++)
        {
            Vec2 a = camera.WorldToScreen(worldPoints[i]);
            Vec2 b = camera.WorldToScreen(worldPoints[(i + 1) % count]);
            result.Add(new DebugSegment(a, b, color));
        }
    }

    private static void AddLines(
        List<DebugSegment> result,
        IReadOnlyList<DebugLine> lines,
        Camera camera,
        Vector4 color)
    {
        foreach (DebugLine line in lines)
        {
            Vec2 a = camera.WorldToScreen(line.Start);
            Vec2 b = camera.WorldToScreen(line.End);
            result.Add(new DebugSegment(a, b, color));
        }
    }
}