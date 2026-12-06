using Physics2D.Math;

namespace Physics2D;

/// <summary>World-space line segment (debug primitive).</summary>
public readonly struct DebugLine
{
    public Vec2 Start { get; }
    public Vec2 End { get; }

    public DebugLine(Vec2 start, Vec2 end)
    {
        Start = start;
        End = end;
    }
}

/// <summary>World-space circle (debug primitive).</summary>
public readonly struct DebugCircle
{
    public Vec2 Center { get; }
    public float Radius { get; }

    public DebugCircle(Vec2 center, float radius)
    {
        Center = center;
        Radius = radius;
    }
}

/// <summary>World-space convex polygon (debug primitive).</summary>
public readonly struct DebugPolygon
{
    public System.Collections.Generic.IReadOnlyList<Vec2> Vertices { get; }

    public DebugPolygon(System.Collections.Generic.IReadOnlyList<Vec2> vertices)
    {
        Vertices = vertices;
    }
}

/// <summary>
/// Debug drawing sink filled by <see cref="World.Step"/> while
/// <see cref="World.DebugDrawEnabled"/> is on. Pure data in world space —
/// the game layer renders it (categories map to colors: shapes, transforms,
/// contacts, joints). Lists are rebuilt every step; read them after Step.
/// </summary>
public class DebugDrawData
{
    /// <summary>Fixture outlines for polygon/box shapes (world-space vertices).</summary>
    public System.Collections.Generic.List<DebugPolygon> Polygons { get; } = new();

    /// <summary>Fixture outlines for circle shapes (world-space center + radius).</summary>
    public System.Collections.Generic.List<DebugCircle> Circles { get; } = new();

    /// <summary>Origin crosses for dynamic/kinematic bodies (two short lines each).</summary>
    public System.Collections.Generic.List<DebugLine> Transforms { get; } = new();

    /// <summary>Short segments along the contact normal at each solved contact point.</summary>
    public System.Collections.Generic.List<DebugLine> Contacts { get; } = new();

    /// <summary>Lines between the world anchors of each joint.</summary>
    public System.Collections.Generic.List<DebugLine> Joints { get; } = new();

    internal void Clear()
    {
        Polygons.Clear();
        Circles.Clear();
        Transforms.Clear();
        Contacts.Clear();
        Joints.Clear();
    }
}