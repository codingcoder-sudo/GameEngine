using System;
using System.Collections.Generic;
using Physics2D.Broadphase;
using Physics2D.Joints;
using Physics2D.Math;
using Physics2D.Shapes;

namespace Physics2D;

/// <summary>
/// The physics simulation: owns bodies, runs the fixed-step pipeline
/// (broadphase -&gt; narrowphase -&gt; soft-contact prepare -&gt; sub-stepped
/// solve {integrate velocities -&gt; warm start -&gt; solve -&gt; integrate
/// positions} -&gt; sleeping) and caches contacts for warm starting.
/// </summary>
public partial class World
{
    // Solver tuning (Box2D-lite style). Shared with joints via internal access.
    // BaumgarteFactor/LinearSlop serve the joints only since M4e2 (contacts
    // are TGS-soft); MaxCorrectionVelocity caps the soft contact push.
    internal const float BaumgarteFactor = 0.2f;
    internal const float LinearSlop = 0.01f;
    internal const float MaxCorrectionVelocity = 10f;
    private const float RestitutionVelocityThreshold = 1f;

    private readonly List<Body> _bodies = new();
    private readonly List<Joint> _joints = new();
    private readonly Dictionary<(int IdA, int IdB), Contact> _contacts = new();
    private readonly Dictionary<(int IdA, int IdB), SensorOverlap> _sensorOverlaps = new();
    private readonly SpatialHashBroadphase _broadphase = new();

    // Body-id pairs currently connected by a joint (rebuilt each step):
    // joined bodies never collide with each other.
    private readonly HashSet<(int, int)> _jointedPairs = new();

    /// <summary>
    /// Raised once per step when a new overlap begins, for both solid contacts
    /// and sensor fixtures. Bodies are reported in canonical id order.
    /// Do not create or destroy bodies inside handlers; defer such changes.
    /// </summary>
    public event Action<ContactEventArgs>? ContactStarted;

    /// <summary>
    /// Raised once when an overlap ends: bodies separated, a body was destroyed
    /// or disabled, or a fixture was removed.
    /// </summary>
    public event Action<ContactEventArgs>? ContactEnded;

    /// <summary>World gravity (m/s^2). Positive Y is up by convention.</summary>
    public Vec2 Gravity { get; set; } = new(0f, -9.81f);

    /// <summary>Fixed simulation step (seconds).</summary>
    public float FixedTimeStep { get; } = 1f / 60f;

    /// <summary>Frame times longer than this are clamped (spiral-of-death guard).</summary>
    public float MaxFrameTime { get; set; } = 0.25f;

    /// <summary>
    /// Enables the continuous collision detection (CCD) sweep: dynamic bodies
    /// moving at least <see cref="CcdMinSweepDistance"/> meters per step are
    /// swept along their path and rolled back to their first-touching pose,
    /// preventing tunneling through thin geometry. See DESIGN.md "M4e1".
    /// </summary>
    public bool CcdEnabled { get; set; } = true;

    /// <summary>
    /// Per-step displacement (meters) at which a dynamic body becomes a CCD
    /// sweep candidate (≈ 12 m/s at the default 60 Hz step). A global
    /// threshold: false positives only cost one cheap sweep. Values ≤ 0 sweep
    /// every moving body; disable entirely with <see cref="CcdEnabled"/>.
    /// </summary>
    public float CcdMinSweepDistance { get; set; } = 0.2f;

    /// <summary>
    /// Softness of the contact constraints in hertz: each contact point behaves
    /// like a spring-damper pushing at this frequency (Box2D v3 default: 30).
    /// Lower values are squishier; higher values are stiffer. The setter
    /// rejects values ≤ 0 — a zero-frequency constraint does nothing, so fail
    /// fast instead of silently passing contacts through.
    /// </summary>
    public float ContactHertz
    {
        get => _contactHertz;
        set
        {
            if (value <= 0f)
                throw new ArgumentOutOfRangeException(nameof(value), "Contact hertz must be positive.");
            _contactHertz = value;
        }
    }

    private float _contactHertz = 30f;

    /// <summary>
    /// Damping ratio of the soft contact constraints (Box2D v3 default: 10).
    /// </summary>
    public float ContactDampingRatio { get; set; } = 10f;

    /// <summary>
    /// Number of TGS soft sub-steps per fixed step (Box2D v3 default: 4).
    /// Sub-stepping replaces the old velocity iterations: every sub-step
    /// integrates velocities, warm-starts and solves contacts and joints, then
    /// integrates positions. Values ≤ 0 are clamped to 1.
    /// </summary>
    public int SubStepCount
    {
        get => _subStepCount;
        set => _subStepCount = value < 1 ? 1 : value;
    }

    private int _subStepCount = 4;

    /// <summary>Meters per pixel-scale unit, consumed by the rendering/game layers.</summary>
    public float PixelsPerMeter { get; set; } = 32f;

    public IReadOnlyList<Body> Bodies => _bodies;

    /// <summary>All joints currently in the world.</summary>
    public IReadOnlyList<Joint> Joints => _joints;

    /// <summary>Total fixed steps executed since the world was created.</summary>
    public long StepCount { get; private set; }

    /// <summary>Leftover time (&lt; one fixed step) in the <see cref="Update"/> accumulator.</summary>
    public float Accumulator { get; private set; }

    /// <summary>
    /// Toggles debug drawing: while true, every <see cref="Step"/> fills
    /// <see cref="DebugDraw"/> with world-space primitives for the game layer
    /// to render. The sink is cleared while this is off.
    /// </summary>
    public bool DebugDrawEnabled { get; set; }

    /// <summary>Debug drawing sink, rebuilt at the end of each enabled step. Read after Step.</summary>
    public DebugDrawData DebugDraw { get; } = new();

    // --- Body management ---

    public Body CreateBody(BodyType type)
    {
        var body = new Body(type);
        _bodies.Add(body);
        return body;
    }

    // --- Joint management ---

    /// <summary>
    /// Creates a joint from a definition. World-space anchors in the def are
    /// converted to body-local offsets immediately, so the joint follows the
    /// bodies. Both bodies must belong to this world and be different.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The definition is null, both bodies are the same, or either body is
    /// not in this world (including bodies that were destroyed).
    /// </exception>
    public Joint CreateJoint(JointDef def)
    {
        if (def is null) throw new InvalidOperationException("Joint definition is null.");
        if (def.BodyA is null || def.BodyB is null)
            throw new InvalidOperationException("Joint definition bodies are null.");
        if (ReferenceEquals(def.BodyA, def.BodyB))
            throw new InvalidOperationException("A joint cannot connect a body to itself.");
        if (!_bodies.Contains(def.BodyA) || !_bodies.Contains(def.BodyB))
            throw new InvalidOperationException("Joint bodies must belong to this world.");

        var transformA = def.BodyA.GetTransform();
        var transformB = def.BodyB.GetTransform();
        Vec2 localAnchorA = transformA.ToLocal(def.AnchorA);
        Vec2 localAnchorB = transformB.ToLocal(def.AnchorB);

        Joint joint = def switch
        {
            DistanceJointDef d => new DistanceJoint(def.BodyA, def.BodyB, localAnchorA, localAnchorB, d.Length),
            RevoluteJointDef d => new RevoluteJoint(def.BodyA, def.BodyB, localAnchorA, localAnchorB)
            {
                EnableMotor = d.EnableMotor,
                MotorSpeed = d.MotorSpeed,
                MaxMotorTorque = d.MaxMotorTorque,
            },
            PrismaticJointDef d => new PrismaticJoint(def.BodyA, def.BodyB, localAnchorA, localAnchorB, d.Axis)
            {
                EnableMotor = d.EnableMotor,
                MotorSpeed = d.MotorSpeed,
                MaxMotorForce = d.MaxMotorForce,
            },
            _ => throw new InvalidOperationException($"Unsupported joint definition type {def.GetType().Name}."),
        };
        joint.UserData = def.UserData;

        _joints.Add(joint);

        // A new joint can start moving bodies: wake any sleeping dynamics.
        def.BodyA.WakeUp();
        def.BodyB.WakeUp();

        return joint;
    }

    /// <summary>Removes a joint from the world. The bodies are untouched.</summary>
    public void DestroyJoint(Joint joint)
    {
        if (joint is null) return;
        _joints.Remove(joint);
    }

    public void DestroyBody(Body body)
    {
        if (!_bodies.Remove(body)) return;

        // Drop joints attached to this body; the partners are left free.
        for (int i = _joints.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_joints[i].BodyA, body) || ReferenceEquals(_joints[i].BodyB, body))
                _joints.RemoveAt(i);
        }

        // Notify listeners about overlaps involving this body before dropping them.
        List<ContactEventArgs>? ended = null;
        List<(int, int)>? stale = null;
        foreach (var (key, contact) in _contacts)
        {
            if (key.IdA != body.Id && key.IdB != body.Id) continue;
            (stale ??= new List<(int, int)>()).Add(key);
            (ended ??= new List<ContactEventArgs>()).Add(BuildEventArgs(contact));
        }
        if (stale != null)
        {
            foreach (var key in stale) _contacts.Remove(key);
        }

        stale = null;
        foreach (var (key, overlap) in _sensorOverlaps)
        {
            if (key.IdA != body.Id && key.IdB != body.Id) continue;
            (stale ??= new List<(int, int)>()).Add(key);
            (ended ??= new List<ContactEventArgs>()).Add(BuildSensorEventArgs(overlap));
        }
        if (stale != null)
        {
            foreach (var key in stale) _sensorOverlaps.Remove(key);
        }

        if (ended != null)
        {
            foreach (var args in ended) ContactEnded?.Invoke(args);
        }
    }

    private static ContactEventArgs BuildSensorEventArgs(SensorOverlap overlap) =>
        new(overlap.FixtureA, overlap.FixtureB, overlap.Point, overlap.Normal);

    // --- Queries ---

    /// <summary>
    /// Casts a ray and returns the closest hit among enabled, non-sensor fixtures.
    /// Sensor fixtures are skipped (they generate no collisions); use the
    /// <paramref name="shouldHit"/> filter for custom selection.
    /// </summary>
    public bool Raycast(Vec2 origin, Vec2 direction, out RayHit hit, Func<Fixture, bool>? shouldHit = null)
    {
        hit = default;
        if (direction.LengthSquared() <= 0f) return false;

        bool found = false;
        float bestFraction = float.MaxValue;

        foreach (var body in _bodies)
        {
            if (!body.Enabled || body.Fixtures.Count == 0) continue;
            if (!RayOverlapsAabb(origin, direction, body.WorldAabb)) continue;

            foreach (var fixture in body.Fixtures)
            {
                if (fixture.IsSensor) continue;
                if (shouldHit != null && !shouldHit(fixture)) continue;

                if (fixture.Shape.RayCast(origin, direction, body.GetTransform(), out var fraction, out var normal) &&
                    fraction < bestFraction)
                {
                    bestFraction = fraction;
                    hit = new RayHit(fixture, origin + direction * fraction, normal, fraction);
                    found = true;
                }
            }
        }

        return found;
    }

    /// <summary>
    /// Casts a ray and returns every hit sorted by distance along the ray,
    /// limited to <paramref name="maxHits"/> results. Same filtering rules as
    /// <see cref="Raycast"/>.
    /// </summary>
    public List<RayHit> RaycastAll(Vec2 origin, Vec2 direction, int maxHits = 4,
        Func<Fixture, bool>? shouldHit = null)
    {
        var hits = new List<RayHit>(maxHits);
        if (direction.LengthSquared() <= 0f) return hits;

        foreach (var body in _bodies)
        {
            if (!body.Enabled || body.Fixtures.Count == 0) continue;
            if (!RayOverlapsAabb(origin, direction, body.WorldAabb)) continue;

            foreach (var fixture in body.Fixtures)
            {
                if (fixture.IsSensor) continue;
                if (shouldHit != null && !shouldHit(fixture)) continue;

                if (fixture.Shape.RayCast(origin, direction, body.GetTransform(), out var fraction, out var normal))
                    hits.Add(new RayHit(fixture, origin + direction * fraction, normal, fraction));
            }
        }

        hits.Sort((a, b) => a.Fraction.CompareTo(b.Fraction));
        if (hits.Count > maxHits) hits.RemoveRange(maxHits, hits.Count - maxHits);
        return hits;
    }

    /// <summary>
    /// Returns every fixture whose bounding box overlaps <paramref name="area"/>.
    /// The test is conservative (AABB-based): a fixture is reported when its
    /// world AABB overlaps, which can happen for a rotated shape whose actual
    /// geometry stays clear of the area. Use <see cref="QueryPoint"/> or a
    /// raycast for exact answers.
    /// Enabled fixtures are reported, sensors included (queries drive triggers
    /// and pickups); disabled bodies are skipped. Results follow body order.
    /// </summary>
    public List<Fixture> QueryAabb(Aabb area, Func<Fixture, bool>? shouldHit = null)
    {
        var results = new List<Fixture>();

        foreach (var body in _bodies)
        {
            if (!body.Enabled || body.Fixtures.Count == 0) continue;
            if (!body.WorldAabb.Overlaps(area)) continue;

            var transform = body.GetTransform();
            foreach (var fixture in body.Fixtures)
            {
                if (shouldHit != null && !shouldHit(fixture)) continue;
                if (fixture.Shape.ComputeAabb(transform).Overlaps(area))
                    results.Add(fixture);
            }
        }

        return results;
    }

    /// <summary>
    /// Returns every enabled fixture whose shape contains <paramref name="point"/>
    /// (boundary counts as inside). Sensors are included; disabled bodies are
    /// skipped. Results follow body order.
    /// </summary>
    public List<Fixture> QueryPoint(Vec2 point, Func<Fixture, bool>? shouldHit = null)
    {
        var results = new List<Fixture>();

        foreach (var body in _bodies)
        {
            if (!body.Enabled || body.Fixtures.Count == 0) continue;
            if (!body.WorldAabb.Contains(point)) continue;

            var local = body.GetTransform().ToLocal(point);
            foreach (var fixture in body.Fixtures)
            {
                if (shouldHit != null && !shouldHit(fixture)) continue;
                if (fixture.Shape.ContainsPoint(local))
                    results.Add(fixture);
            }
        }

        return results;
    }

    /// <summary>
    /// Slab test: does the ray segment (origin to origin + direction) overlap the AABB?
    /// Used as a cheap reject before per-fixture casts.
    /// </summary>
    private static bool RayOverlapsAabb(Vec2 origin, Vec2 direction, Aabb aabb)
    {
        for (int axis = 0; axis < 2; axis++)
        {
            float o = axis == 0 ? origin.X : origin.Y;
            float d = axis == 0 ? direction.X : direction.Y;
            float min = axis == 0 ? aabb.Min.X : aabb.Min.Y;
            float max = axis == 0 ? aabb.Max.X : aabb.Max.Y;

            if (MathF.Abs(d) < 1e-8f)
            {
                if (o < min || o > max) return false; // parallel and outside the slab
            }
            else
            {
                float t0 = (min - o) / d;
                float t1 = (max - o) / d;
                if (t0 > t1) (t0, t1) = (t1, t0);
                if (t1 < 0f || t0 > 1f) return false; // slab interval misses segment [0, 1]
            }
        }
        return true;
    }

    // --- Stepping ---

    /// <summary>
    /// Advance the simulation by <paramref name="elapsed"/> seconds of real
    /// time, running as many fixed <see cref="FixedTimeStep"/> steps as fit.
    /// </summary>
    public void Update(float elapsed)
    {
        if (elapsed <= 0f) return;
        if (elapsed > MaxFrameTime) elapsed = MaxFrameTime;

        Accumulator += elapsed;
        while (Accumulator >= FixedTimeStep)
        {
            Step(FixedTimeStep);
            Accumulator -= FixedTimeStep;
        }
    }

    /// <summary>Run exactly one fixed step. Prefer <see cref="Update"/> from a game loop.</summary>
    public void Step(float dt)
    {
        foreach (var body in _bodies) body.CapturePreviousTransform();

        RebuildJointedPairs();

        _broadphase.Build(_bodies);

        // CCD sweep (M4e1): roll fast bodies back to their first-touching pose.
        // The broadphase is rebuilt only when a clamp happened: a fast body's
        // pre-move AABB may not overlap its target's, so the first Build never
        // proposed the pair — after clamping, the rebuild makes the touch real.
        // Note (M4e2): gravity now lives inside the sub-step loop, so the sweep
        // sees pre-gravity velocities — off by at most g*dt (~0.16 m/s) against
        // a ~12 m/s sweep threshold.
        if (CcdEnabled && SweepFastBodies(dt))
            _broadphase.Build(_bodies);

        UpdateContacts(dt);
        PrepareSoftContacts(dt);

        // Joint per-step prepare: full-dt anchors/bias and ONE warm start
        // (joints keep their Baumgarte bias; softness for joints is a
        // follow-up). The cached state is then re-solved every sub-step.
        foreach (var joint in _joints)
        {
            if (!IsActive(joint.BodyA) && !IsActive(joint.BodyB))
            {
                if (!joint.MotorEnabled) continue;
                if (joint.BodyA.Type == BodyType.Dynamic) joint.BodyA.WakeUp();
                if (joint.BodyB.Type == BodyType.Dynamic) joint.BodyB.WakeUp();
            }
            WakeJointPartner(joint);
            joint.PrepareBodies(dt);
        }

        // TGS soft sub-stepping (M4e2): instead of iterating the velocity
        // constraints, integrate and solve at a higher rate. Each sub-step:
        // gravity/forces -> contact warm start -> joints -> soft contacts ->
        // positions -> relax.
        float h = dt / SubStepCount;
        for (int substep = 0; substep < SubStepCount; substep++)
        {
            IntegrateVelocities(h);
            WarmStartContacts();

            foreach (var joint in _joints)
            {
                if (!IsActive(joint.BodyA) && !IsActive(joint.BodyB)) continue;
                joint.SolveVelocityConstraints();
            }

            SolveContactsSoft();
            IntegratePositionsSub(h);

            // Relax pass (solver2d s2Solve_SoftStep): one hard velocity solve
            // per sub-step after position integration — no position push, no
            // impulse decay. It removes the warm-start overshoot the biased
            // pass leaves in resting contacts (measured on a 10-box stack:
            // max |v| 0.214 -> <= 0.010). The anchor gates this on
            // extraIterations > 0 and runs it exactly once per sub-step — the
            // sample's secondaryIterations = 2 only ENABLES it; the soft-step
            // solver has no inner relax loop — so one unconditional pass
            // matches anchor default behavior. Contacts only: joints keep
            // their Baumgarte bias per M4e2 scope.
            SolveContactsSoft(useBias: false);
        }

        // Single AABB refresh for the whole step (the broadphase is already
        // built; consumers of WorldAabb run on the next step or in debug draw).
        foreach (var body in _bodies)
        {
            if (body.Type == BodyType.Static || !body.Enabled || body.IsSleeping) continue;
            body.RefreshWorldAabb();
        }

        UpdateSleeping(dt);

        foreach (var body in _bodies) body.ClearForces();

        if (DebugDrawEnabled) PopulateDebugDraw();
        else DebugDraw.Clear();

        StepCount++;
    }

    /// <summary>Rebuild the jointed-pair set: joined bodies skip collision entirely.</summary>
    private void RebuildJointedPairs()
    {
        _jointedPairs.Clear();
        foreach (var joint in _joints)
        {
            int idA = joint.BodyA.Id, idB = joint.BodyB.Id;
            _jointedPairs.Add(idA < idB ? (idA, idB) : (idB, idA));
        }
    }

    // --- Step pipeline ---

    private void IntegrateVelocities(float dt)
    {
        foreach (var body in _bodies)
        {
            if (body.Type != BodyType.Dynamic || !body.Enabled || body.IsSleeping) continue;

            Vec2 acceleration = Gravity * body.GravityScale + body.Force * body.InvMass;
            body.LinearVelocity += acceleration * dt;
            body.AngularVelocity += body.Torque * body.InvInertia * dt;

            // Implicit damping: stable for any dt.
            if (body.LinearDamping > 0f)
                body.LinearVelocity *= 1f / (1f + dt * body.LinearDamping);
            if (body.AngularDamping > 0f)
                body.AngularVelocity *= 1f / (1f + dt * body.AngularDamping);
        }
    }

    /// <summary>
    /// Wake pre-pass for the contact pipeline: a sleeping dynamic body that
    /// touches an awake dynamic/kinematic body wakes up. Runs to a fixed point
    /// over all broadphase pairs so the wake propagates through chains of
    /// sleeping bodies and EVERY pair below observes one consistent sleep
    /// state for the whole step. Deciding wakes lazily inside
    /// <see cref="ShouldPairCollide"/> instead leaks pair iteration order into
    /// the sleep state: a body woken late in the loop still has its earlier
    /// pairs (e.g. the ground contact beneath it) marked inactive, so it wakes
    /// without support, sinks under the stack above, and the whole stack
    /// collapses — observed as a periodic jitter spike in tall stacks.
    /// Mirrors Box2D's island-wide wake semantics. Jointed pairs are excluded
    /// here (joints wake their partners separately in Step).
    /// </summary>
    private void WakeSleepingBodies()
    {
        bool wokeAny;
        do
        {
            wokeAny = false;
            foreach (var (a, b) in _broadphase.Pairs)
            {
                if (TryWake(a, b)) wokeAny = true;
                if (TryWake(b, a)) wokeAny = true;
            }
        }
        while (wokeAny);
    }

    /// <summary>Wake <paramref name="sleeper"/> if <paramref name="neighbor"/> is awake and non-static.</summary>
    private bool TryWake(Body sleeper, Body neighbor)
    {
        if (!sleeper.IsSleeping || sleeper.Type != BodyType.Dynamic || !sleeper.Enabled) return false;
        if (!neighbor.Enabled) return false;
        if (neighbor.Type == BodyType.Static || neighbor.IsSleeping) return false;

        int idA = sleeper.Id < neighbor.Id ? sleeper.Id : neighbor.Id;
        int idB = sleeper.Id < neighbor.Id ? neighbor.Id : sleeper.Id;
        if (_jointedPairs.Contains((idA, idB))) return false;

        sleeper.WakeUp();
        return true;
    }

    private bool ShouldPairCollide(Body a, Body b)
    {
        if (!a.Enabled || !b.Enabled) return false;
        if (a.Type != BodyType.Dynamic && b.Type != BodyType.Dynamic) return false;

        // Bodies connected by a joint never collide with each other.
        int idA = a.Id < b.Id ? a.Id : b.Id;
        int idB = a.Id < b.Id ? b.Id : a.Id;
        if (_jointedPairs.Contains((idA, idB))) return false;

        // Sleep/wake consistency is established by the WakeSleepingBodies
        // pre-pass in UpdateContacts BEFORE any pair is evaluated, so this
        // method stays a pure query (no wake side effects here).

        // Only solve pairs with at least one active body (awake dynamic or
        // kinematic). A sleeping body resting on static geometry must not
        // receive solver impulses.
        return IsActive(a) || IsActive(b);
    }

    private static bool IsActive(Body body) =>
        body.Type == BodyType.Dynamic ? !body.IsSleeping : body.Type == BodyType.Kinematic;

    /// <summary>
    /// One-way platform rule with hysteresis. A fresh pair is accepted only if
    /// the mover's bottom was at or above the fixture's top surface at the end
    /// of the previous step (reconstructed from velocity, since
    /// PreviousPosition still equals Position at this point in the step). An
    /// established contact is kept unconditionally: the soft contacts'
    /// separation push after a catch would otherwise read as "rising" and
    /// drop the contact, letting the body sink back through the platform.
    /// </summary>
    private static bool OneWayAllows(
        Fixture oneWayFixture, Body platformBody, Body otherBody, float dt, bool hadContact)
    {
        if (hadContact) return true;

        float relativeVy = otherBody.LinearVelocity.Y - platformBody.LinearVelocity.Y;
        float surfaceTop = oneWayFixture.Shape.ComputeAabb(platformBody.GetTransform()).Max.Y;

        // Approximate the mover's bottom at the end of the previous step:
        // current bottom minus one step of travel. The solver's post-gravity
        // velocity overshoots the last step's travel by ~g*dt^2, well within
        // LinearSlop.
        float previousBottom = otherBody.WorldAabb.Min.Y - relativeVy * dt;
        return previousBottom >= surfaceTop - LinearSlop;
    }

    private void UpdateContacts(float dt)
    {
        var newContacts = new Dictionary<(int, int), Contact>(_contacts.Count);
        var newSensorOverlaps = new Dictionary<(int, int), SensorOverlap>();

        // The jointed-pair set is rebuilt at the top of Step (before CCD).

        // Wake pre-pass: must complete BEFORE any pair activity is decided
        // below, or pair iteration order leaks into the sleep state (see
        // WakeSleepingBodies for the failure mode this prevents).
        WakeSleepingBodies();

        foreach (var (rawA, rawB) in _broadphase.Pairs)
        {
            if (!ShouldPairCollide(rawA, rawB))
            {
                // Inactive pair (e.g. a sleeping body resting on static
                // geometry): keep the cached contact so warm-start state
                // survives and no spurious ContactEnded fires. Pairs whose
                // bodies were destroyed/disabled simply stop being enumerated.
                Body carryA = rawA, carryB = rawB;
                if (carryA.Id > carryB.Id) (carryA, carryB) = (carryB, carryA);
                if (carryA.Enabled && carryB.Enabled)
                {
                    if (_contacts.TryGetValue((carryA.Id, carryB.Id), out var carried))
                    {
                        carried.Solve = false;
                        newContacts[(carryA.Id, carryB.Id)] = carried;
                    }
                    if (_sensorOverlaps.TryGetValue((carryA.Id, carryB.Id), out var carriedSensor))
                        newSensorOverlaps[(carryA.Id, carryB.Id)] = carriedSensor;
                }
                continue;
            }

            // Canonical order: BodyA.Id < BodyB.Id (stable cache keys).
            Body bodyA = rawA, bodyB = rawB;
            if (bodyA.Id > bodyB.Id) (bodyA, bodyB) = (bodyB, bodyA);

            // One-way hysteresis: a contact established on a previous step
            // keeps the pair eligible (see OneWayAllows).
            bool hadOneWayContact = _contacts.ContainsKey((bodyA.Id, bodyB.Id));

            foreach (var fixtureA in bodyA.Fixtures)
            {
                foreach (var fixtureB in bodyB.Fixtures)
                {
                    if (!fixtureA.ShouldCollide(fixtureB)) continue;

                    // One-way platforms only block bodies falling onto them from
                    // above. Gate here (before sensors/contacts) so events and
                    // warm-start state follow the same rule; when the gate flips
                    // off mid-flight the cached contact simply disappears and
                    // ContactEnded fires on the next diff.
                    if (fixtureA.IsOneWay && !OneWayAllows(fixtureA, bodyA, bodyB, dt, hadOneWayContact)) continue;
                    if (fixtureB.IsOneWay && !OneWayAllows(fixtureB, bodyB, bodyA, dt, hadOneWayContact)) continue;

                    // Sensor fixtures generate overlap events but no contacts:
                    // they are tracked separately and never reach the solver.
                    if (fixtureA.IsSensor || fixtureB.IsSensor)
                    {
                        if (Collision.Collide(fixtureA, bodyA, fixtureB, bodyB, out var sensorManifold) &&
                            sensorManifold.PointCount > 0)
                        {
                            newSensorOverlaps[(bodyA.Id, bodyB.Id)] = new SensorOverlap
                            {
                                FixtureA = fixtureA,
                                FixtureB = fixtureB,
                                Point = sensorManifold.Point0,
                                Normal = sensorManifold.Normal,
                            };
                        }
                        continue;
                    }

                    if (!Collision.Collide(fixtureA, bodyA, fixtureB, bodyB, out var manifold) ||
                        manifold.PointCount == 0)
                        continue;

                    var key = (bodyA.Id, bodyB.Id);
                    if (!_contacts.TryGetValue(key, out var contact))
                    {
                        contact = new Contact
                        {
                            BodyA = bodyA,
                            BodyB = bodyB,
                            FixtureA = fixtureA,
                            FixtureB = fixtureB,
                            Friction = MathF.Sqrt(fixtureA.Friction * fixtureB.Friction),
                            Restitution = MathF.Max(fixtureA.Restitution, fixtureB.Restitution),
                        };
                    }
                    else
                    {
                        // Same body pair, possibly different fixtures (compound bodies):
                        // keep the first fixture pair but refresh materials.
                        contact.FixtureA = fixtureA;
                        contact.FixtureB = fixtureB;
                        contact.Friction = MathF.Sqrt(fixtureA.Friction * fixtureB.Friction);
                        contact.Restitution = MathF.Max(fixtureA.Restitution, fixtureB.Restitution);
                    }

                    contact.Solve = true;

                    contact.Normal = manifold.Normal;
                    RefreshContactPoints(contact, manifold);
                    newContacts[key] = contact;
                }
            }
        }

        // Diff against the previous step to derive begin/end events, then swap
        // in the new caches. Events fire after the swap so handlers see a
        // consistent world state.
        List<ContactEventArgs>? started = null;
        List<ContactEventArgs>? ended = null;

        foreach (var (key, contact) in _contacts)
        {
            if (newContacts.ContainsKey(key)) continue;
            (ended ??= new List<ContactEventArgs>()).Add(BuildEventArgs(contact));
        }
        foreach (var (key, overlap) in _sensorOverlaps)
        {
            if (newSensorOverlaps.ContainsKey(key)) continue;
            (ended ??= new List<ContactEventArgs>()).Add(BuildSensorEventArgs(overlap));
        }
        foreach (var (key, contact) in newContacts)
        {
            if (_contacts.ContainsKey(key)) continue;
            (started ??= new List<ContactEventArgs>()).Add(BuildEventArgs(contact));
        }
        foreach (var (key, overlap) in newSensorOverlaps)
        {
            if (_sensorOverlaps.ContainsKey(key)) continue;
            (started ??= new List<ContactEventArgs>()).Add(BuildSensorEventArgs(overlap));
        }

        _contacts.Clear();
        foreach (var kvp in newContacts) _contacts[kvp.Key] = kvp.Value;

        _sensorOverlaps.Clear();
        foreach (var kvp in newSensorOverlaps) _sensorOverlaps[kvp.Key] = kvp.Value;

        if (started != null)
        {
            foreach (var args in started) ContactStarted?.Invoke(args);
        }
        if (ended != null)
        {
            foreach (var args in ended) ContactEnded?.Invoke(args);
        }
    }

    private static ContactEventArgs BuildEventArgs(Contact contact)
    {
        var transformA = contact.BodyA.GetTransform();
        Vec2 point = contact.PointCount > 0
            ? transformA.ToWorld(contact.Points[0].LocalAnchorA)
            : contact.BodyA.Position;
        return new ContactEventArgs(contact.FixtureA, contact.FixtureB, point, contact.Normal);
    }

    private static void RefreshContactPoints(Contact contact, in Manifold manifold)
    {
        var transformA = contact.BodyA.GetTransform();
        var transformB = contact.BodyB.GetTransform();

        int oldCount = contact.PointCount;
        contact.PointCount = manifold.PointCount;

        for (int i = 0; i < manifold.PointCount; i++)
        {
            (Vec2 point, float penetration, uint featureId) = i == 0
                ? (manifold.Point0, manifold.Penetration0, manifold.FeatureId0)
                : (manifold.Point1, manifold.Penetration1, manifold.FeatureId1);

            var cached = new ContactPoint
            {
                LocalAnchorA = transformA.ToLocal(point),
                LocalAnchorB = transformB.ToLocal(point),
                FeatureId = featureId,
                Penetration = penetration,
            };

            // Warm starting: carry accumulated impulses over for matching feature ids.
            for (int j = 0; j < oldCount; j++)
            {
                if (contact.Points[j].FeatureId == featureId)
                {
                    cached.NormalImpulse = contact.Points[j].NormalImpulse;
                    cached.TangentImpulse = contact.Points[j].TangentImpulse;
                    break;
                }
            }

            contact.Points[i] = cached;
        }
    }

    /// <summary>
    /// Bakes the per-step soft-constraint state for every solved contact:
    /// fixed anchors, the absolute-separation base, mass terms, the
    /// restitution target, and the soft coefficients derived from
    /// <see cref="ContactHertz"/>/<see cref="ContactDampingRatio"/> at the
    /// sub-step rate (pairs involving a static or kinematic body are solved at
    /// 2× hertz, matching Box2D v3). See DESIGN.md "M4e2".
    /// </summary>
    private void PrepareSoftContacts(float dt)
    {
        float h = dt / SubStepCount;
        float invH = h > 0f ? 1f / h : 0f;

        foreach (var contact in _contacts.Values)
        {
            if (!contact.Solve) continue; // inactive pair: retained, not solved

            // Hertz clamp (Box2D v3 order): clamp the configured hertz to an
            // eighth of the sub-step rate FIRST, then double it for pairs with
            // an immovable body (InvMass == 0 covers static and kinematic) —
            // those converge faster against a fixed partner.
            float hertz = ContactHertz;
            float maxHertz = 0.125f * invH;
            if (hertz > maxHertz) hertz = maxHertz;
            if (contact.BodyA.InvMass == 0f || contact.BodyB.InvMass == 0f) hertz *= 2f;

            // Soft-constraint coefficients (b2MakeSoft): with ω = 2π·hertz,
            // a1 = 2ζ + h·ω and c = h·ω·a1 —
            // BiasRate = ω/a1, ImpulseScale = 1/(1+c), MassScale = c/(1+c).
            float omega = 2f * MathF.PI * hertz;
            float a1 = 2f * ContactDampingRatio + h * omega;
            float c = h * omega * a1;
            contact.BiasRate = omega / a1;
            contact.ImpulseScale = 1f / (1f + c);
            contact.MassScale = c * contact.ImpulseScale;

            var transformA = contact.BodyA.GetTransform();
            var transformB = contact.BodyB.GetTransform();
            Vec2 normal = contact.Normal;
            Vec2 tangent = new(normal.Y, -normal.X);
            Vec2 posDelta = contact.BodyB.Position - contact.BodyA.Position;

            for (int i = 0; i < contact.PointCount; i++)
            {
                var point = contact.Points[i];
                point.RA0 = transformA.ToWorld(point.LocalAnchorA) - contact.BodyA.Position;
                point.RB0 = transformB.ToWorld(point.LocalAnchorB) - contact.BodyB.Position;

                // Restitution target from the pre-solve approach velocity.
                Vec2 vRel = PointVelocity(contact.BodyB, point.RB0) - PointVelocity(contact.BodyA, point.RA0);
                float vn = Vec2.Dot(vRel, normal);
                point.RestitutionTarget =
                    vn < -RestitutionVelocityThreshold ? -contact.Restitution * vn : 0f;

                // Separation base K of the absolute form
                // s = dot((posB − posA) + (RB0 − RA0), n) + K, chosen so s
                // equals the step-start separation (−Penetration). Absolute
                // positions make s drift-free across sub-steps.
                float separation0 = -point.Penetration;
                point.SeparationBase =
                    separation0 - Vec2.Dot(posDelta + (point.RB0 - point.RA0), normal);

                // Mass terms at the baked anchors (1/k; 0 when degenerate).
                float crossAN = Vec2.Cross(point.RA0, normal);
                float crossBN = Vec2.Cross(point.RB0, normal);
                float kNormal = contact.BodyA.InvMass + contact.BodyB.InvMass
                    + contact.BodyA.InvInertia * crossAN * crossAN
                    + contact.BodyB.InvInertia * crossBN * crossBN;
                point.NormalMass = kNormal > 0f ? 1f / kNormal : 0f;

                float crossAT = Vec2.Cross(point.RA0, tangent);
                float crossBT = Vec2.Cross(point.RB0, tangent);
                float kTangent = contact.BodyA.InvMass + contact.BodyB.InvMass
                    + contact.BodyA.InvInertia * crossAT * crossAT
                    + contact.BodyB.InvInertia * crossBT * crossBT;
                point.TangentMass = kTangent > 0f ? 1f / kTangent : 0f;

                contact.Points[i] = point;
            }
        }
    }

    /// <summary>
    /// Re-applies the accumulated contact impulses at the baked anchors. Runs
    /// at the start of every sub-step (TGS soft step), so each sub-step begins
    /// from the previous one's converged impulses.
    /// </summary>
    private void WarmStartContacts()
    {
        foreach (var contact in _contacts.Values)
        {
            if (!contact.Solve) continue;

            Vec2 normal = contact.Normal;
            Vec2 tangent = new(normal.Y, -normal.X);

            for (int i = 0; i < contact.PointCount; i++)
            {
                var point = contact.Points[i];
                Vec2 impulse = normal * point.NormalImpulse + tangent * point.TangentImpulse;
                ApplyImpulse(contact.BodyA, -impulse, point.RA0);
                ApplyImpulse(contact.BodyB, impulse, point.RB0);
            }
        }
    }

    /// <summary>
    /// Solve all solved contacts as soft spring-damper constraints: the normal
    /// target is the clamped position push, replaced by the restitution target
    /// while one is armed, and the impulse update decays the stored impulse by
    /// <c>ImpulseScale</c> each sub-step (Erin Catto's TGS soft step). Friction
    /// stays a second pass, Coulomb-clamped by the current normal impulse.
    /// With <c>useBias = false</c> this is the relax pass: a hard velocity
    /// solve (massScale 1, impulseScale 0, no position push) that removes the
    /// warm-start overshoot left by the biased pass (solver2d semantics).
    /// Points with an armed restitution target skip the normal solve in the
    /// relax pass — their target velocity is the solution, not overshoot.
    /// </summary>
    private void SolveContactsSoft(bool useBias = true)
    {
        foreach (var contact in _contacts.Values)
        {
            if (!contact.Solve) continue;

            Vec2 normal = contact.Normal;
            Vec2 tangent = new(normal.Y, -normal.X);
            Vec2 posDelta = contact.BodyB.Position - contact.BodyA.Position;

            for (int i = 0; i < contact.PointCount; i++)
            {
                var point = contact.Points[i];
                Vec2 rA = point.RA0;
                Vec2 rB = point.RB0;

                // --- Normal constraint (soft push, restitution replaces it) ---
                Vec2 vRel = PointVelocity(contact.BodyB, rB) - PointVelocity(contact.BodyA, rA);
                float vn = Vec2.Dot(vRel, normal);

                float s = Vec2.Dot(posDelta + (rB - rA), normal) + point.SeparationBase;

                float massScale = contact.MassScale;
                float impulseScale = contact.ImpulseScale;
                float bias = 0f; // unused when skipNormal (relax + armed restitution)
                bool skipNormal = false;

                if (useBias)
                {
                    // Raw push target: MassScale is applied ONCE, by the impulse
                    // update below (solver2d bakes biasCoefficient = ω/a1 raw and
                    // multiplies by massCoefficient in the solve — pre-scaling here
                    // would square MassScale and soften the contact twice over).
                    // Separating points (s > 0) get push = 0: no speculative
                    // solve (tested and rejected — never settles; see DESIGN.md).
                    float push =
                        System.Math.Min(contact.BiasRate * System.Math.Max(-s, 0f),
                            MaxCorrectionVelocity);

                    // Restitution fold: an active restitution target REPLACES the
                    // position push instead of adding to it. At first contact a
                    // fast body is already penetrating by ~v*dt, and stacking the
                    // push on the bounce target injects extra energy (measured:
                    // effective e ~ 0.66 for a configured 0.5). The bounce speed
                    // alone clears the penetration within the step; whatever is
                    // left over is resolved by the push on following steps, where
                    // vn > 0 keeps the restitution target at zero.
                    float target = point.RestitutionTarget > 0f ? point.RestitutionTarget : push;
                    bias = -target; // push (or restitution target) as a negative bias
                }
                else if (point.RestitutionTarget > 0f)
                {
                    // Relax skip: the relax pass removes warm-start overshoot
                    // from RESTING contacts, whose target velocity is zero. A
                    // point with an armed restitution target is mid-bounce —
                    // its non-zero target is the solution, not overshoot — so
                    // a hard vn->0 solve here would erase the bounce the
                    // biased pass just applied (measured: apex collapse). The
                    // target disarms itself once the body separates
                    // (vn >= -threshold in PrepareSoftContacts), so the skip
                    // is self-limiting. solver2d has no restitution in its
                    // solver, so it offers no anchor for this case.
                    // Skip the normal solve below; friction still runs
                    // (Coulomb-clamped by the biased pass's normal impulse).
                    skipNormal = true;
                }
                else
                {
                    // Relax pass: hard velocity solve, no position push, no
                    // impulse decay (solver2d: massScale = 1, impulseScale = 0).
                    bias = 0f;
                    massScale = 1f;
                    impulseScale = 0f;
                }

                if (point.NormalMass > 0f && !skipNormal)
                {
                    float dnPn = -point.NormalMass * (massScale * vn + massScale * bias)
                        - impulseScale * point.NormalImpulse;
                    float newPn = System.Math.Max(point.NormalImpulse + dnPn, 0f);
                    dnPn = newPn - point.NormalImpulse;
                    point.NormalImpulse = newPn;

                    Vec2 impulse = normal * dnPn;
                    ApplyImpulse(contact.BodyA, -impulse, rA);
                    ApplyImpulse(contact.BodyB, impulse, rB);
                }

                // --- Friction constraint (Coulomb, clamped by normal impulse) ---
                vRel = PointVelocity(contact.BodyB, rB) - PointVelocity(contact.BodyA, rA);
                float vt = Vec2.Dot(vRel, tangent);

                if (point.TangentMass > 0f)
                {
                    float dnPt = -point.TangentMass * vt;
                    float maxPt = contact.Friction * point.NormalImpulse;
                    float newPt = System.Math.Clamp(point.TangentImpulse + dnPt, -maxPt, maxPt);
                    dnPt = newPt - point.TangentImpulse;
                    point.TangentImpulse = newPt;

                    Vec2 impulse = tangent * dnPt;
                    ApplyImpulse(contact.BodyA, -impulse, rA);
                    ApplyImpulse(contact.BodyB, impulse, rB);
                }

                contact.Points[i] = point;
            }
        }
    }

    private void IntegratePositionsSub(float h)
    {
        foreach (var body in _bodies)
        {
            if (body.Type == BodyType.Static || !body.Enabled || body.IsSleeping) continue;

            body.Position += body.LinearVelocity * h;
            body.Angle += body.AngularVelocity * h;
        }
    }

    private void UpdateSleeping(float dt)
    {
        foreach (var body in _bodies)
        {
            if (body.Type != BodyType.Dynamic || !body.Enabled || body.IsSleeping) continue;

            bool slow =
                body.LinearVelocity.LengthSquared() < body.SleepLinearTolerance * body.SleepLinearTolerance &&
                body.AngularVelocity * body.AngularVelocity < body.SleepAngularTolerance * body.SleepAngularTolerance;

            if (slow)
            {
                body.SleepTimer += dt;
                if (body.SleepTimer >= body.TimeToSleep) body.Sleep();
            }
            else
            {
                body.SleepTimer = 0f;
            }
        }
    }

    // --- Helpers ---

    /// <summary>Velocity of the point at offset <c>r</c> from a body's center.</summary>
    internal static Vec2 PointVelocity(Body body, Vec2 r) =>
        body.LinearVelocity + body.AngularVelocity * new Vec2(-r.Y, r.X);

    /// <summary>Applies a linear impulse at offset <c>r</c> from a body's center.</summary>
    internal static void ApplyImpulse(Body body, Vec2 impulse, Vec2 r)
    {
        body.LinearVelocity += impulse * body.InvMass;
        body.AngularVelocity += body.InvInertia * Vec2.Cross(r, impulse);
    }

    /// <summary>
    /// Wakes a sleeping dynamic body when its joint partner is active (an
    /// awake dynamic or a kinematic body), mirroring the contact wake rule.
    /// Static partners never wake anyone.
    /// </summary>
    private static void WakeJointPartner(Joint joint)
    {
        Body a = joint.BodyA;
        Body b = joint.BodyB;
        if (a.Type == BodyType.Dynamic && a.IsSleeping && IsActive(b)) a.WakeUp();
        if (b.Type == BodyType.Dynamic && b.IsSleeping && IsActive(a)) b.WakeUp();
    }

    // --- Debug drawing ---

    private const float DebugCrossHalfLength = 0.1f;
    private const float DebugContactSegmentLength = 0.2f;

    /// <summary>
    /// Rebuilds <see cref="DebugDraw"/> from the current world state: fixture
    /// outlines (sensors included), origin crosses for dynamic/kinematic
    /// bodies, contact-normal segments for solved contacts, and lines between
    /// joint anchors.
    /// </summary>
    private void PopulateDebugDraw()
    {
        var debug = DebugDraw;
        debug.Clear();

        foreach (var body in _bodies)
        {
            if (!body.Enabled || body.Fixtures.Count == 0) continue;
            var transform = body.GetTransform();

            foreach (var fixture in body.Fixtures)
            {
                switch (fixture.Shape)
                {
                    case PolygonShape polygon:
                    {
                        var vertices = new Vec2[polygon.Vertices.Count];
                        for (int i = 0; i < polygon.Vertices.Count; i++)
                            vertices[i] = transform.ToWorld(polygon.Vertices[i]);
                        debug.Polygons.Add(new DebugPolygon(vertices));
                        break;
                    }
                    case CircleShape circle:
                        debug.Circles.Add(new DebugCircle(transform.Position, circle.Radius));
                        break;
                }
            }

            if (body.Type != BodyType.Static)
            {
                Vec2 p = body.Position;
                debug.Transforms.Add(new DebugLine(
                    p + new Vec2(DebugCrossHalfLength, 0f), p - new Vec2(DebugCrossHalfLength, 0f)));
                debug.Transforms.Add(new DebugLine(
                    p + new Vec2(0f, DebugCrossHalfLength), p - new Vec2(0f, DebugCrossHalfLength)));
            }
        }

        foreach (var contact in _contacts.Values)
        {
            if (!contact.Solve || contact.PointCount == 0) continue;
            var transformA = contact.BodyA.GetTransform();
            for (int i = 0; i < contact.PointCount; i++)
            {
                Vec2 point = transformA.ToWorld(contact.Points[i].LocalAnchorA);
                debug.Contacts.Add(new DebugLine(
                    point, point + contact.Normal * DebugContactSegmentLength));
            }
        }

        foreach (var joint in _joints)
            debug.Joints.Add(new DebugLine(joint.GetWorldAnchorA(), joint.GetWorldAnchorB()));
    }
}