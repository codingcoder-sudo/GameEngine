using Physics2D.Math;
using Physics2D.Shapes;

namespace Physics2D;

/// <summary>
/// A rigid body: position, velocity, mass properties and a list of fixtures.
/// In v1 fixtures sit at the body origin, so the body origin is the center of
/// mass for dynamic bodies.
/// </summary>
public class Body
{
    private static int s_nextId;

    /// <summary>Unique, monotonically increasing id assigned at construction (single-threaded).</summary>
    public int Id { get; } = ++s_nextId;

    public BodyType Type { get; }

    // --- Transform (current state) ---
    public Vec2 Position { get; internal set; }
    public float Angle { get; internal set; }

    /// <summary>Previous-step transform, kept for render interpolation (v1 renders current state).</summary>
    public Vec2 PreviousPosition { get; private set; }
    public float PreviousAngle { get; private set; }

    // --- Motion state ---
    public Vec2 LinearVelocity { get; set; }
    public float AngularVelocity { get; set; }

    /// <summary>Force accumulator, cleared every step by the world.</summary>
    public Vec2 Force { get; private set; }

    /// <summary>Torque accumulator, cleared every step by the world.</summary>
    public float Torque { get; private set; }

    // --- Mass properties (recomputed when fixtures change) ---
    public float Mass { get; private set; }
    public float InvMass { get; private set; }
    public float Inertia { get; private set; }
    public float InvInertia { get; private set; }

    // --- Simulation options ---

    /// <summary>Velocity damping per second (linear drag).</summary>
    public float LinearDamping { get; set; }

    /// <summary>Angular damping per second.</summary>
    public float AngularDamping { get; set; }

    /// <summary>Scales world gravity for this body.</summary>
    public float GravityScale { get; set; } = 1f;

    /// <summary>Disable collision/response for this body without removing it.</summary>
    public bool Enabled { get; set; } = true;

    private bool _fixedRotation;

    /// <summary>Lock rotation (platformer characters, conveyor crates).</summary>
    public bool FixedRotation
    {
        get => _fixedRotation;
        set
        {
            if (_fixedRotation == value) return;
            _fixedRotation = value;
            RecomputeMassProperties();
        }
    }

    // --- Sleeping (per-body threshold + timer; island sleeping is a follow-up) ---

    /// <summary>Below this speed (m/s) the body counts toward sleeping.</summary>
    public float SleepLinearTolerance { get; set; } = 0.01f;

    /// <summary>Below this spin (rad/s) the body counts toward sleeping.</summary>
    public float SleepAngularTolerance { get; set; } = 2f * MathF.PI / 180f;

    /// <summary>How long slow motion must persist before the body sleeps (seconds).</summary>
    public float TimeToSleep { get; set; } = 0.5f;

    /// <summary>Accumulated time with motion below the sleep tolerances.</summary>
    public float SleepTimer { get; internal set; }

    /// <summary>True once the body has fallen asleep; it is skipped by integration until woken.</summary>
    public bool IsSleeping { get; private set; }

    public IReadOnlyList<Fixture> Fixtures => _fixtures;
    private readonly List<Fixture> _fixtures = new();

    private Aabb _worldAabb;

    public Body(BodyType type)
    {
        Type = type;
        GravityScale = 1f;
    }

    /// <summary>World-space AABB enclosing all fixtures. Updated by <see cref="SetTransform"/> and fixture changes.</summary>
    public Aabb WorldAabb => _worldAabb;

    /// <summary>Current transform (position + angle) as a value type.</summary>
    public Transform GetTransform() => new(Position, Angle);

    // --- Fixtures ---

    public Fixture CreateFixture(Shape shape, FixtureDef? def = null)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var fixture = new Fixture(this, shape, def ?? new FixtureDef());
        _fixtures.Add(fixture);
        RecomputeMassProperties();
        UpdateWorldAabb();
        return fixture;
    }

    public void DestroyFixture(Fixture fixture)
    {
        if (_fixtures.Remove(fixture))
        {
            RecomputeMassProperties();
            UpdateWorldAabb();
        }
    }

    // --- Forces and impulses ---

    /// <summary>Accumulate a force at the center of mass (newtons).</summary>
    public void ApplyForce(Vec2 force) => Force += force;

    /// <summary>Accumulate a force applied at a world-space point; adds torque.</summary>
    public void ApplyForceAtPoint(Vec2 force, Vec2 worldPoint)
    {
        Force += force;
        Torque += Vec2.Cross(worldPoint - Position, force);
    }

    /// <summary>Instantaneous change in momentum: v += impulse / mass.</summary>
    public void ApplyLinearImpulse(Vec2 impulse)
    {
        WakeUp();
        LinearVelocity += impulse * InvMass;
    }

    /// <summary>Instantaneous change in angular momentum: w += impulse / inertia.</summary>
    public void ApplyAngularImpulse(float impulse)
    {
        WakeUp();
        AngularVelocity += impulse * InvInertia;
    }

    // --- Transform control ---

    /// <summary>Teleport the body. Clears velocities? No — set them explicitly if needed.</summary>
    public void SetTransform(Vec2 position, float angle)
    {
        Position = position;
        Angle = angle;
        UpdateWorldAabb();
        WakeUp();
    }

    /// <summary>Store the current transform as the previous-step snapshot (called by the world each step).</summary>
    public void CapturePreviousTransform()
    {
        PreviousPosition = Position;
        PreviousAngle = Angle;
    }

    // --- Sleeping ---

    public void WakeUp()
    {
        IsSleeping = false;
        SleepTimer = 0f;
    }

    public void Sleep()
    {
        IsSleeping = true;
        SleepTimer = 0f;
        LinearVelocity = Vec2.Zero;
        AngularVelocity = 0f;
    }

    // --- Internals ---

    /// <summary>Clear the force/torque accumulators (called by the world at the end of a step).</summary>
    internal void ClearForces()
    {
        Force = Vec2.Zero;
        Torque = 0f;
    }

    private void RecomputeMassProperties()
    {
        if (Type != BodyType.Dynamic)
        {
            Mass = 0f;
            InvMass = 0f;
            Inertia = 0f;
            InvInertia = 0f;
            return;
        }

        float mass = 0f, inertia = 0f;
        foreach (var fixture in _fixtures)
        {
            mass += fixture.MassData.Mass;
            inertia += fixture.MassData.Inertia;
        }

        Mass = mass;
        InvMass = mass > 0f ? 1f / mass : 0f;
        Inertia = inertia;
        InvInertia = (!FixedRotation && inertia > 0f) ? 1f / inertia : 0f;
    }

    private void UpdateWorldAabb()
    {
        if (_fixtures.Count == 0)
        {
            _worldAabb = new Aabb(Position, Position);
            return;
        }

        var transform = GetTransform();
        _worldAabb = _fixtures[0].Shape.ComputeAabb(transform);
        for (int i = 1; i < _fixtures.Count; i++)
            _worldAabb = _worldAabb.Enclose(_fixtures[i].Shape.ComputeAabb(transform));
    }

    /// <summary>Recompute the world AABB (e.g. after FixedRotation or external shape changes).</summary>
    internal void RefreshWorldAabb() => UpdateWorldAabb();
}