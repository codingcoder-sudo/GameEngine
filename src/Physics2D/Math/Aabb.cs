namespace Physics2D.Math;

/// <summary>
/// Axis-aligned bounding box. Min/Max are normalized by the constructor.
/// </summary>
public struct Aabb
{
    public Vec2 Min;
    public Vec2 Max;

    public Aabb(Vec2 min, Vec2 max)
    {
        if (min.X > max.X) (min.X, max.X) = (max.X, min.X);
        if (min.Y > max.Y) (min.Y, max.Y) = (max.Y, min.Y);
        Min = min;
        Max = max;
    }

    public static Aabb FromCenterAndExtents(Vec2 center, Vec2 extents) =>
        new(center - extents, center + extents);

    public bool Overlaps(Aabb other) =>
        Min.X <= other.Max.X && Max.X >= other.Min.X &&
        Min.Y <= other.Max.Y && Max.Y >= other.Min.Y;

    /// <summary>Boundary is inclusive.</summary>
    public bool Contains(Vec2 point) =>
        point.X >= Min.X && point.X <= Max.X &&
        point.Y >= Min.Y && point.Y <= Max.Y;

    public bool Contains(Aabb other) =>
        other.Min.X >= Min.X && other.Max.X <= Max.X &&
        other.Min.Y >= Min.Y && other.Max.Y <= Max.Y;

    public Aabb Expanded(float margin) =>
        new(Min - new Vec2(margin, margin), Max + new Vec2(margin, margin));

    public Aabb Enclose(Aabb other) =>
        new(Vec2.Min(Min, other.Min), Vec2.Max(Max, other.Max));

    public Vec2 Center() => (Min + Max) * 0.5f;

    public Vec2 Size() => Max - Min;

    public override string ToString() => $"[{Min} .. {Max}]";
}