using Physics2D.Math;

namespace Physics2D.Joints;

/// <summary>
/// Base definition for creating a joint via <c>World.CreateJoint</c>.
/// Anchors are world-space points at creation time; they are converted to
/// body-local offsets immediately.
/// </summary>
public abstract class JointDef
{
    public Body BodyA = null!;
    public Body BodyB = null!;

    /// <summary>Anchor point on body A, world space at creation.</summary>
    public Vec2 AnchorA;

    /// <summary>Anchor point on body B, world space at creation.</summary>
    public Vec2 AnchorB;

    /// <summary>Free to hang user data on the created joint.</summary>
    public object? UserData;
}

/// <summary>
/// Keeps the two anchor points a fixed distance apart (rope/strut/link).
/// Rigid in v1: no spring/damper softness (Box2D-lite has none either);
/// revisit only if a game actually needs elastic links.
/// </summary>
public class DistanceJointDef : JointDef
{
    /// <summary>Target distance between anchors (meters). Must be positive.</summary>
    public float Length = 1f;
}

/// <summary>
/// Pins the two anchor points together, allowing free relative rotation
/// (hinge/pivot). Optional motor drives the relative angle toward a target
/// speed. Limits are not implemented in v1.
/// </summary>
public class RevoluteJointDef : JointDef
{
    /// <summary>Turn the motor on to drive relative rotation.</summary>
    public bool EnableMotor;

    /// <summary>Target relative angular velocity (rad/s) when the motor is on.</summary>
    public float MotorSpeed;

    /// <summary>Maximum torque the motor may apply (N·m).</summary>
    public float MaxMotorTorque = 1000f;
}

/// <summary>
/// Pins the two anchor points together and allows sliding only along
/// <see cref="Axis"/> (expressed in body A's local frame), locking relative
/// rotation. Optional motor drives translation along the axis. Limits are not
/// implemented in v1.
/// </summary>
public class PrismaticJointDef : JointDef
{
    /// <summary>Slide direction, in body A's local frame. Must be unit length.</summary>
    public Vec2 Axis = Vec2.UnitX;

    /// <summary>Drive translation along the axis at this speed (m/s).</summary>
    public bool EnableMotor;

    /// <summary>Target speed along the axis (m/s) when the motor is on.</summary>
    public float MotorSpeed;

    /// <summary>Maximum force the motor may apply (N).</summary>
    public float MaxMotorForce = 1000f;
}