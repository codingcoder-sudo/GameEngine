using System;
using Physics2D.Math;

namespace Physics2D.Shapes;

/// <summary>Circle centered at the shape origin.</summary>
public class CircleShape : Shape
{
    public float Radius { get; }

    public CircleShape(float radius)
    {
        if (radius <= 0)
            throw new ArgumentException("Radius must be positive.", nameof(radius));
        Radius = radius;
    }

    public override float Area => MathF.PI * Radius * Radius;

    public override MassData ComputeMass(float density)
    {
        float mass = density * Area;
        return new MassData
        {
            Mass = mass,
            Inertia = 0.5f * mass * Radius * Radius, // solid disk: 0.5 * m * r^2
            Center = Vec2.Zero,
        };
    }

    public override Vec2 GetSupport(Vec2 direction) => direction.Normalized() * Radius;

    public override bool ContainsPoint(Vec2 localPoint) =>
        localPoint.LengthSquared() <= Radius * Radius;

    public override Aabb ComputeAabb(Transform transform) =>
        Aabb.FromCenterAndExtents(transform.Position, new Vec2(Radius, Radius));

    public override bool RayCast(Vec2 origin, Vec2 direction, in Transform transform,
        out float fraction, out Vec2 normal)
    {
        fraction = 0f;
        normal = Vec2.Zero;

        float dirLength = direction.Length();
        if (dirLength <= 0f) return false;

        Vec2 center = transform.Position; // circle is centered at the shape origin
        Vec2 m = origin - center;
        Vec2 d = direction * (1f / dirLength);

        // |m + t d|^2 = r^2  =>  t^2 + 2 b t + c = 0
        float b = Vec2.Dot(m, d);
        float c = Vec2.Dot(m, m) - Radius * Radius;

        if (c < 0f) return false; // origin inside the circle: no hit

        float disc = b * b - c;
        if (disc < 0f) return false; // misses the circle

        float sqrtDisc = MathF.Sqrt(disc);
        float t = -b - sqrtDisc; // nearest (entry) root
        if (t < 0f || t > dirLength) return false; // circle outside the segment

        fraction = t / dirLength;
        normal = (origin + d * t - center).Normalized();
        return true;
    }
}