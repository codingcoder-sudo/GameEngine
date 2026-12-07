using Physics2D.Math;

namespace Physics2D.Joints;

/// <summary>
/// Base class for joints. Joints are solved by the world's sequential-impulse
/// solver with warm starting, alongside contacts: position error is fed back
/// through a Baumgarte bias in the velocity constraints (no separate position
/// pass), and accumulated impulses persist between steps. Since M4e2 the
/// contacts are TGS-soft and solved per sub-step, while joints keep their hard
/// Baumgarte bias (joint softness is a follow-up).
///
/// Anchors are given in world coordinates at construction and stored as
/// body-local offsets, so they follow the bodies as they move.
///
/// Bodies connected by a joint do not collide with each other while joined.
/// </summary>
public abstract class Joint
{
    public Body BodyA { get; }
    public Body BodyB { get; }

    /// <summary>Anchor point on body A, in A's local space.</summary>
    public Vec2 LocalAnchorA { get; internal set; }

    /// <summary>Anchor point on body B, in B's local space.</summary>
    public Vec2 LocalAnchorB { get; internal set; }

    /// <summary>Free to hang user data on joints, same convention as fixtures/bodies.</summary>
    public object? UserData { get; set; }

    protected Joint(Body bodyA, Body bodyB, Vec2 localAnchorA, Vec2 localAnchorB)
    {
        BodyA = bodyA;
        BodyB = bodyB;
        LocalAnchorA = localAnchorA;
        LocalAnchorB = localAnchorB;
    }

    /// <summary>World-space anchor on body A (recomputed each call).</summary>
    public Vec2 GetWorldAnchorA() => BodyA.GetTransform().ToWorld(LocalAnchorA);

    /// <summary>World-space anchor on body B (recomputed each call).</summary>
    public Vec2 GetWorldAnchorB() => BodyB.GetTransform().ToWorld(LocalAnchorB);

    /// <summary>
    /// True while this joint's motor is active. The world uses this to wake
    /// dynamic bodies connected by a motor-on joint, so enabling a motor at
    /// runtime is never a no-op against a sleeping body.
    /// </summary>
    internal virtual bool MotorEnabled => false;

    /// <summary>
    /// Called by the world once per step before the sub-step loop: caches
    /// per-step quantities (anchors, bias terms) and applies the warm-start
    /// impulse once (the accumulated impulse itself is never reset).
    /// </summary>
    internal abstract void PrepareBodies(float dt);

    /// <summary>
    /// Solves one velocity-impulse pass against the state cached by
    /// <see cref="PrepareBodies"/>. Called by the world once per sub-step
    /// (M4e2 TGS sub-stepping replaced the old velocity iterations).
    /// </summary>
    internal abstract void SolveVelocityConstraints();

    /// <summary>
    /// Baumgarte bias for a scalar position error: drives the error toward
    /// zero (with slop), clamped to the world's max correction velocity.
    /// </summary>
    protected static float SignedBias(float error, float invDt)
    {
        float magnitude = World.BaumgarteFactor * invDt
            * MathF.Max(MathF.Abs(error) - World.LinearSlop, 0f);
        return System.Math.Clamp(MathF.Sign(error) * magnitude, -World.MaxCorrectionVelocity, World.MaxCorrectionVelocity);
    }
}