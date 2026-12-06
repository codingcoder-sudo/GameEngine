using Physics2D.Math;

namespace Physics2D.Joints;

/// <summary>
/// Pins two anchor points onto a common slide line and lets body B slide
/// relative to body A only along <see cref="LocalAxis"/> (expressed in body
/// A's local frame); relative rotation is locked. Optional motor drives
/// translation along the axis. Limits are not implemented in v1.
///
/// Constraint set: perpendicular-linear (anchor separation along the axis
/// perpendicular is held at zero), rotation lock, and an optional clamped
/// axial motor. The axial component of the anchor separation is free — that
/// is the sliding degree of freedom.
/// </summary>
public class PrismaticJoint : Joint
{
    /// <summary>Slide direction in body A's local frame. Must be unit length.</summary>
    public Vec2 LocalAxis { get; set; }

    /// <summary>Turn the motor on to drive translation along the axis.</summary>
    public bool EnableMotor { get; set; }

    /// <summary>Target speed along the axis (m/s) when the motor is on.</summary>
    public float MotorSpeed { get; set; }

    /// <summary>Maximum motor force (N); bounds the motor impulse per step.</summary>
    public float MaxMotorForce { get; set; } = 1000f;

    internal override bool MotorEnabled => EnableMotor;

    private float _referenceAngle;    // relative angle at creation: the lock target
    private Vec2 _rA;                 // anchor A relative to body A center, per step
    private Vec2 _rB;
    private Vec2 _axisWorld;          // slide axis in world space, per step
    private Vec2 _perpWorld;          // perpendicular of the axis, per step
    private float _perpBias;          // Baumgarte target for the perpendicular constraint
    private float _rotationBias;      // Baumgarte target for the rotation lock
    private float _perpImpulse;       // accumulated perpendicular impulse (warm starting)
    private float _rotationImpulse;   // accumulated rotation-lock impulse
    private float _motorImpulse;      // accumulated motor impulse (clamped)
    private float _maxMotorImpulse;

    internal PrismaticJoint(Body bodyA, Body bodyB, Vec2 localAnchorA, Vec2 localAnchorB, Vec2 axis)
        : base(bodyA, bodyB, localAnchorA, localAnchorB)
    {
        LocalAxis = axis;
        _referenceAngle = bodyB.Angle - bodyA.Angle;
    }

    internal override void PrepareBodies(float dt)
    {
        float invDt = dt > 0f ? 1f / dt : 0f;
        var transformA = BodyA.GetTransform();
        var transformB = BodyB.GetTransform();
        Vec2 pA = transformA.ToWorld(LocalAnchorA);
        Vec2 pB = transformB.ToWorld(LocalAnchorB);
        _rA = pA - BodyA.Position;
        _rB = pB - BodyB.Position;

        // World-space axis: rotate A's local axis by A's current angle.
        float c = MathF.Cos(BodyA.Angle);
        float s = MathF.Sin(BodyA.Angle);
        _axisWorld = new Vec2(c * LocalAxis.X - s * LocalAxis.Y, s * LocalAxis.X + c * LocalAxis.Y);
        _perpWorld = new Vec2(-_axisWorld.Y, _axisWorld.X);

        // Baumgarte biases: perpendicular anchor separation -> 0, relative
        // angle -> the value it had at creation.
        Vec2 separation = pB - pA;
        _perpBias = SignedBias(Vec2.Dot(separation, _perpWorld), invDt);
        _rotationBias = SignedBias((BodyB.Angle - BodyA.Angle) - _referenceAngle, invDt);

        _maxMotorImpulse = MaxMotorForce * dt;

        // Warm starts.
        if (_perpImpulse != 0f)
        {
            Vec2 impulse = _perpWorld * _perpImpulse;
            World.ApplyImpulse(BodyA, -impulse, _rA);
            World.ApplyImpulse(BodyB, impulse, _rB);
        }
        if (_rotationImpulse != 0f)
        {
            BodyA.AngularVelocity -= _rotationImpulse * BodyA.InvInertia;
            BodyB.AngularVelocity += _rotationImpulse * BodyB.InvInertia;
        }
        if (EnableMotor && _motorImpulse != 0f)
        {
            Vec2 impulse = _axisWorld * _motorImpulse;
            World.ApplyImpulse(BodyA, -impulse, _rA);
            World.ApplyImpulse(BodyB, impulse, _rB);
        }
    }

    internal override void SolveVelocityConstraints()
    {
        // Bias terms were computed once per step in PrepareBodies.
        float iMA = BodyA.InvMass, iMB = BodyB.InvMass;
        float iIA = BodyA.InvInertia, iIB = BodyB.InvInertia;

        // --- Perpendicular linear constraint: anchor separation along perp -> 0 ---
        Vec2 vRel = World.PointVelocity(BodyB, _rB) - World.PointVelocity(BodyA, _rA);
        float cdotPerp = Vec2.Dot(vRel, _perpWorld);
        float crossAP = Vec2.Cross(_rA, _perpWorld);
        float crossBP = Vec2.Cross(_rB, _perpWorld);
        float kPerp = iMA + iMB + iIA * crossAP * crossAP + iIB * crossBP * crossBP;
        if (kPerp > 0f)
        {
            float lambda = -(_perpBias + cdotPerp) / kPerp;
            _perpImpulse += lambda;
            Vec2 impulse = _perpWorld * lambda;
            World.ApplyImpulse(BodyA, -impulse, _rA);
            World.ApplyImpulse(BodyB, impulse, _rB);
        }

        // --- Rotation lock: relative angular velocity -> 0 ---
        float cdotRot = BodyB.AngularVelocity - BodyA.AngularVelocity;
        float kRot = iIA + iIB;
        if (kRot > 0f)
        {
            float lambda = -(_rotationBias + cdotRot) / kRot;
            _rotationImpulse += lambda;
            BodyA.AngularVelocity -= lambda * iIA;
            BodyB.AngularVelocity += lambda * iIB;
        }

        // --- Motor: anchor-point velocity along the axis -> MotorSpeed (clamped) ---
        if (EnableMotor)
        {
            vRel = World.PointVelocity(BodyB, _rB) - World.PointVelocity(BodyA, _rA);
            float cdotAxis = Vec2.Dot(vRel, _axisWorld) - MotorSpeed;
            float crossAA = Vec2.Cross(_rA, _axisWorld);
            float crossBA = Vec2.Cross(_rB, _axisWorld);
            float kAxis = iMA + iMB + iIA * crossAA * crossAA + iIB * crossBA * crossBA;
            if (kAxis > 0f)
            {
                float lambda = -cdotAxis / kAxis;
                float newImpulse = System.Math.Clamp(_motorImpulse + lambda, -_maxMotorImpulse, _maxMotorImpulse);
                lambda = newImpulse - _motorImpulse;
                _motorImpulse = newImpulse;

                Vec2 impulse = _axisWorld * lambda;
                World.ApplyImpulse(BodyA, -impulse, _rA);
                World.ApplyImpulse(BodyB, impulse, _rB);
            }
        }
    }
}