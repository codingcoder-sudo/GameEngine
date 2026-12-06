namespace Physics2D.Math;

/// <summary>
/// Rigid 2D transform: position + rotation. The rotation matrix is cached so
/// repeated transforms in solver loops stay cheap.
/// </summary>
public struct Transform
{
    public Vec2 Position;
    public float Angle;
    public Mat22 R;

    public static readonly Transform Identity = new(Vec2.Zero, 0f);

    public Transform(Vec2 position, float angle)
    {
        Position = position;
        Angle = angle;
        R = Mat22.FromAngle(angle);
    }

    /// <summary>Local point to world space.</summary>
    public Vec2 ToWorld(Vec2 local) => Position + R.Mul(local);

    /// <summary>World point to local space.</summary>
    public Vec2 ToLocal(Vec2 world) => R.Transpose().Mul(world - Position);
}