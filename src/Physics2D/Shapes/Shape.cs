using Physics2D.Math;

namespace Physics2D.Shapes;

/// <summary>
/// Base class for collision shapes. Shapes are immutable and can be shared
/// between fixtures.
/// </summary>
public abstract class Shape
{
    /// <summary>Area of the shape (positive, in square meters).</summary>
    public abstract float Area { get; }

    /// <summary>Mass properties at the given density (kg/m^2 in 2D).</summary>
    public abstract MassData ComputeMass(float density);

    /// <summary>
    /// Point on the shape (local space) that maximizes the dot product with
    /// <paramref name="direction"/>.
    /// </summary>
    public abstract Vec2 GetSupport(Vec2 direction);

    /// <summary>World-space AABB of the shape under the given transform.</summary>
    public abstract Aabb ComputeAabb(Transform transform);

    /// <summary>
    /// Cast a ray against the shape at the identity transform. See the
    /// transform overload for semantics.
    /// </summary>
    public bool RayCast(Vec2 origin, Vec2 direction, out float fraction, out Vec2 normal) =>
        RayCast(origin, direction, Transform.Identity, out fraction, out normal);

    /// <summary>
    /// Cast a ray against the shape placed under <paramref name="transform"/>.
    /// On success, <paramref name="fraction"/> is the hit distance divided by the
    /// direction length (so the hit point is <c>origin + fraction * direction</c>)
    /// and <paramref name="normal"/> is the outward surface normal at the hit.
    /// Rays that start inside the shape report no hit (Box2D-lite semantics);
    /// <paramref name="direction"/> may be any length, limiting the segment.
    /// </summary>
    public abstract bool RayCast(Vec2 origin, Vec2 direction, in Transform transform,
        out float fraction, out Vec2 normal);

    /// <summary>
    /// True when <paramref name="localPoint"/> (shape-local space) lies inside
    /// or on the boundary of the shape.
    /// </summary>
    public abstract bool ContainsPoint(Vec2 localPoint);
}