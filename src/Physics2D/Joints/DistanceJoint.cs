using Physics2D.Math;

namespace Physics2D.Joints;

/// <summary>
/// Keeps two anchor points a fixed distance apart (rope/strut/link).
/// Rigid bilateral constraint solved with warm starting; position error is
/// fed back through a Baumgarte bias like contacts.
/// </summary>
public class DistanceJoint : Joint
{
    /// <summary>Target distance between the anchors (meters). Live-editable.</summary>
    public float Length { get; set; }

    private float _impulse;    // accumulated scalar impulse (warm starting)
    private Vec2 _direction;   // unit vector A -> B, cached per step
    private Vec2 _rA;          // anchor A relative to body A center, cached per step
    private Vec2 _rB;
    private float _bias;

    internal DistanceJoint(Body bodyA, Body bodyB, Vec2 localAnchorA, Vec2 localAnchorB, float length)
        : base(bodyA, bodyB, localAnchorA, localAnchorB)
    {
        Length = length;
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

        Vec2 d = pB - pA;
        float len = d.Length();
        _direction = len > 1e-6f ? d * (1f / len) : new Vec2(1f, 0f);
        _bias = SignedBias(len - Length, invDt);

        // Warm start: re-apply last step's accumulated impulse.
        if (_impulse != 0f)
        {
            Vec2 impulse = _direction * _impulse;
            World.ApplyImpulse(BodyA, -impulse, _rA);
            World.ApplyImpulse(BodyB, impulse, _rB);
        }
    }

    internal override void SolveVelocityConstraints()
    {
        Vec2 vRel = World.PointVelocity(BodyB, _rB) - World.PointVelocity(BodyA, _rA);
        float cdot = Vec2.Dot(vRel, _direction);

        float crossAN = Vec2.Cross(_rA, _direction);
        float crossBN = Vec2.Cross(_rB, _direction);
        float k = BodyA.InvMass + BodyB.InvMass
            + BodyA.InvInertia * crossAN * crossAN
            + BodyB.InvInertia * crossBN * crossBN;
        if (k <= 0f) return;

        float lambda = -(_bias + cdot) / k;
        _impulse += lambda;

        Vec2 impulse = _direction * lambda;
        World.ApplyImpulse(BodyA, -impulse, _rA);
        World.ApplyImpulse(BodyB, impulse, _rB);
    }
}