using Physics2D.Math;

namespace Physics2D;

/// <summary>
/// Mass properties of a shape at a given density, expressed in the shape's
/// local frame (Center is relative to the shape origin).
/// </summary>
public struct MassData
{
    public float Mass;
    public float Inertia;
    public Vec2 Center;
}