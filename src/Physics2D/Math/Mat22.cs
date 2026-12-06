using System;

namespace Physics2D.Math;

/// <summary>
/// 2x2 matrix stored as columns. Used for rotation (and later, inertia
/// tensors). Column-major: C1 is the image of the x axis, C2 of the y axis.
/// </summary>
public struct Mat22
{
    public Vec2 C1;
    public Vec2 C2;

    public static readonly Mat22 Identity = new(new Vec2(1, 0), new Vec2(0, 1));

    public Mat22(Vec2 c1, Vec2 c2)
    {
        C1 = c1;
        C2 = c2;
    }

    public static Mat22 FromAngle(float angle)
    {
        float c = MathF.Cos(angle);
        float s = MathF.Sin(angle);
        return new Mat22(new Vec2(c, s), new Vec2(-s, c));
    }

    /// <summary>Multiply matrix by vector: M * v.</summary>
    public Vec2 Mul(Vec2 v) => C1 * v.X + C2 * v.Y;

    /// <summary>Multiply two matrices: M1 * M2.</summary>
    public Mat22 Mul(Mat22 m) => new(Mul(m.C1), Mul(m.C2));

    public static Mat22 operator *(Mat22 a, Mat22 b) => a.Mul(b);

    public static Vec2 operator *(Mat22 m, Vec2 v) => m.Mul(v);

    /// <summary>Transpose (for rotations this is the inverse).</summary>
    public Mat22 Transpose() => new(new Vec2(C1.X, C2.X), new Vec2(C1.Y, C2.Y));

    public float Det() => C1.X * C2.Y - C1.Y * C2.X;

    public override string ToString() => $"[{C1.X} {C2.X}; {C1.Y} {C2.Y}]";
}