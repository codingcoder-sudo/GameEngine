using Physics2D.Math;

namespace Physics2D.Joints;

/// <summary>
/// Pins two anchor points together (hinge/pivot): a 2D point-to-point
/// constraint solved as a coupled 2x2 system, plus an optional angular motor.
/// Relative rotation is free; limits are not implemented in v1.
/// </summary>
public class RevoluteJoint : Joint
{
    /// <summary>Turn the motor on to drive relative rotation.</summary>
    public bool EnableMotor { get; set; }

    /// <summary>Target relative angular velocity (rad/s).</summary>
    public float MotorSpeed { get; set; }

    /// <summary>Maximum motor torque (N·m); bounds the motor impulse per step.</summary>
    public float MaxMotorTorque { get; set; } = 1000f;

    internal override bool MotorEnabled => EnableMotor;

    private Vec2 _rA;
    private Vec2 _rB;
    private Vec2 _bias;           // Baumgarte velocity target for the point-to-point constraint
    private Vec2 _impulse;        // accumulated point-to-point impulse (warm starting)
    private float _motorImpulse;  // accumulated motor impulse (clamped)
    private float _maxMotorImpulse;

    internal RevoluteJoint(Body bodyA, Body bodyB, Vec2 localAnchorA, Vec2 localAnchorB)
        : base(bodyA, bodyB, localAnchorA, localAnchorB)
    {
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

        // Anchor separation is the position error; drive it to zero.
        Vec2 error = pB - pA;
        float errLen = error.Length();
        float scale = errLen > World.LinearSlop
            ? System.Math.Min(World.BaumgarteFactor * invDt * (errLen - World.LinearSlop) / errLen,
                World.MaxCorrectionVelocity / errLen)
            : 0f;
        _bias = error * scale;

        _maxMotorImpulse = MaxMotorTorque * dt;

        // Warm starts.
        if (_impulse.LengthSquared() > 0f)
        {
            World.ApplyImpulse(BodyA, -_impulse, _rA);
            World.ApplyImpulse(BodyB, _impulse, _rB);
        }
        if (EnableMotor && _motorImpulse != 0f)
        {
            BodyA.AngularVelocity -= _motorImpulse * BodyA.InvInertia;
            BodyB.AngularVelocity += _motorImpulse * BodyB.InvInertia;
        }
    }

    internal override void SolveVelocityConstraints()
    {
        // --- Point-to-point (coupled 2x2) ---
        Vec2 vRel = World.PointVelocity(BodyB, _rB) - World.PointVelocity(BodyA, _rA);
        Vec2 rhs = -(_bias + vRel);

        float imA = BodyA.InvMass, imB = BodyB.InvMass;
        float iIA = BodyA.InvInertia, iIB = BodyB.InvInertia;
        float k11 = imA + imB + iIA * _rA.Y * _rA.Y + iIB * _rB.Y * _rB.Y;
        float k12 = -(iIA * _rA.X * _rA.Y + iIB * _rB.X * _rB.Y);
        float k22 = imA + imB + iIA * _rA.X * _rA.X + iIB * _rB.X * _rB.X;

        float det = k11 * k22 - k12 * k12;
        if (det > 1e-12f)
        {
            Vec2 impulse = new(
                (k22 * rhs.X - k12 * rhs.Y) / det,
                (-k12 * rhs.X + k11 * rhs.Y) / det);
            _impulse += impulse;
            World.ApplyImpulse(BodyA, -impulse, _rA);
            World.ApplyImpulse(BodyB, impulse, _rB);
        }

        // --- Motor (relative angular velocity, clamped) ---
        if (EnableMotor)
        {
            float cdot = BodyB.AngularVelocity - BodyA.AngularVelocity - MotorSpeed;
            float k = iIA + iIB;
            if (k > 0f)
            {
                float lambda = -cdot / k;
                float newImpulse = System.Math.Clamp(_motorImpulse + lambda, -_maxMotorImpulse, _maxMotorImpulse);
                lambda = newImpulse - _motorImpulse;
                _motorImpulse = newImpulse;

                BodyA.AngularVelocity -= lambda * iIA;
                BodyB.AngularVelocity += lambda * iIB;
            }
        }
    }
}