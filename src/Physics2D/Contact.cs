using Physics2D.Math;

namespace Physics2D;

/// <summary>
/// Per-point cached contact data. Accumulated impulses are persisted across
/// steps (warm starting) and matched by feature id. The soft-constraint state
/// (fixed anchors, separation base, mass terms) is baked once per step by the
/// world's prepare pass (M4e2 TGS soft contacts).
/// </summary>
internal struct ContactPoint
{
    /// <summary>Contact anchor in body A's local space.</summary>
    public Vec2 LocalAnchorA;

    /// <summary>Contact anchor in body B's local space.</summary>
    public Vec2 LocalAnchorB;

    /// <summary>Feature id from the narrowphase, used to match points across steps.</summary>
    public uint FeatureId;

    /// <summary>Penetration depth along the normal at contact creation time.</summary>
    public float Penetration;

    /// <summary>Restitution target separation velocity for this step.</summary>
    public float RestitutionTarget;

    /// <summary>
    /// Fixed anchor offset from body A's center, baked at step start (the
    /// rotated local anchor). Used for velocity evaluation, mass terms,
    /// impulse application and warm starting for the whole step.
    /// </summary>
    public Vec2 RA0;

    /// <summary>Fixed anchor offset from body B's center, baked at step start.</summary>
    public Vec2 RB0;

    /// <summary>
    /// Constant of the absolute separation form
    /// <c>s = dot((posB − posA) + (RB0 − RA0), n) + K</c>, chosen so <c>s</c>
    /// equals the step-start separation (<c>−Penetration</c>). Absolute and
    /// drift-free across sub-steps.
    /// </summary>
    public float SeparationBase;

    /// <summary>Effective mass along the normal at this point (1/kNormal; 0 if degenerate).</summary>
    public float NormalMass;

    /// <summary>Effective mass along the tangent at this point (1/kTangent; 0 if degenerate).</summary>
    public float TangentMass;

    /// <summary>Accumulated normal impulse (warm starting state).</summary>
    public float NormalImpulse;

    /// <summary>Accumulated tangent (friction) impulse (warm starting state).</summary>
    public float TangentImpulse;
}

/// <summary>
/// Persistent contact between two fixtures, cached across steps by the world
/// for warm starting. Bodies are kept in canonical order (BodyA.Id &lt; BodyB.Id).
/// </summary>
internal sealed class Contact
{
    public Body BodyA = null!;
    public Body BodyB = null!;
    public Fixture FixtureA = null!;
    public Fixture FixtureB = null!;

    /// <summary>World-space collision normal, always BodyA -&gt; BodyB.</summary>
    public Vec2 Normal;

    /// <summary>Mixed friction coefficient (sqrt of the product).</summary>
    public float Friction;

    /// <summary>Mixed restitution (max of the two fixtures).</summary>
    public float Restitution;

    public int PointCount;

    /// <summary>
    /// False while the pair is inactive (e.g. asleep): the contact is retained
    /// for event diffing and warm-start continuity but receives no impulses.
    /// </summary>
    public bool Solve = true;

    // --- TGS soft-constraint coefficients, baked once per step by the world's
    // prepare pass from ContactHertz/ContactDampingRatio at the sub-step rate
    // (static pairs are solved at 2× hertz). See DESIGN.md M4e2.

    /// <summary>Soft bias rate <c>ω / (2ζ + h·ω)</c> (Box2D <c>b2MakeSoft</c>).</summary>
    public float BiasRate;

    /// <summary>Soft position-correction mass scale <c>c / (1 + c)</c>.</summary>
    public float MassScale;

    /// <summary>Soft impulse decay scale <c>1 / (1 + c)</c>.</summary>
    public float ImpulseScale;

    public readonly ContactPoint[] Points = new ContactPoint[2];
}

/// <summary>
/// Cached overlap between two sensor-involving fixture pairs. Tracked only to
/// drive ContactStarted/ContactEnded; sensor pairs never reach the solver.
/// </summary>
internal struct SensorOverlap
{
    public Fixture FixtureA;
    public Fixture FixtureB;
    public Vec2 Point;
    public Vec2 Normal;
}