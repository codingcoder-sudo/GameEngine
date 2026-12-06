using System;

namespace Physics2D.Math;

/// <summary>
/// 2D vector, single precision (matches typical game/physics pipelines).
/// Right-handed coordinate system, Y-up by convention in the simulation.
/// </summary>
public struct Vec2 : IEquatable<Vec2>
{
    public float X;
    public float Y;

    public static readonly Vec2 Zero = new(0, 0);
    public static readonly Vec2 UnitX = new(1, 0);
    public static readonly Vec2 UnitY = new(0, 1);

    public Vec2(float x, float y)
    {
        X = x;
        Y = y;
    }

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, float s) => new(a.X * s, a.Y * s);
    public static Vec2 operator *(float s, Vec2 a) => new(a.X * s, a.Y * s);
    public static Vec2 operator -(Vec2 a) => new(-a.X, -a.Y);

    public static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;

    /// <summary>Z component of the 3D cross product (a.X*b.Y - a.Y*b.X).</summary>
    public static float Cross(Vec2 a, Vec2 b) => a.X * b.Y - a.Y * b.X;

    /// <summary>90 degree counter-clockwise rotation: (-Y, X).</summary>
    public Vec2 Perp() => new(-Y, X);

    public float LengthSquared() => X * X + Y * Y;

    public float Length() => MathF.Sqrt(LengthSquared());

    /// <summary>Unit vector in the same direction; zero vector stays zero.</summary>
    public Vec2 Normalized()
    {
        float len = Length();
        return len > 0 ? new Vec2(X / len, Y / len) : Zero;
    }

    public static float Distance(Vec2 a, Vec2 b) => (a - b).Length();

    /// <summary>Rotate counter-clockwise by <paramref name="angle"/> radians.</summary>
    public Vec2 Rotated(float angle)
    {
        float c = MathF.Cos(angle);
        float s = MathF.Sin(angle);
        return new Vec2(X * c - Y * s, X * s + Y * c);
    }

    /// <summary>Reflect this vector about the plane with normal <paramref name="normal"/> (must be unit).</summary>
    public Vec2 Reflect(Vec2 normal) => this - normal * (2 * Vec2.Dot(this, normal));

    public static Vec2 Lerp(Vec2 a, Vec2 b, float t) => a + (b - a) * t;

    public static Vec2 Min(Vec2 a, Vec2 b) => new(MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y));

    public static Vec2 Max(Vec2 a, Vec2 b) => new(MathF.Max(a.X, b.X), MathF.Max(a.Y, b.Y));

    public bool Equals(Vec2 other) => X.Equals(other.X) && Y.Equals(other.Y);

    public override bool Equals(object? obj) => obj is Vec2 other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(X, Y);

    public override string ToString() => $"({X:0.###}, {Y:0.###})";
}