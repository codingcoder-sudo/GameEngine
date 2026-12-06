using Physics2D.Math;

namespace Physics2D;

/// <summary>
/// Per-point cached contact data. Accumulated impulses are persisted across
/// steps (warm starting) and matched by feature id.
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

    /// <summary>Baumgarte bias velocity for this step (clamped).</summary>
    public float Bias;

    /// <summary>Restitution target separation velocity for this step.</summary>
    public float RestitutionTarget;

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