using System.Collections.Generic;
using Physics2D.Math;

namespace Physics2D;

/// <summary>
/// Continuous collision detection (M4e1): dynamic bodies whose per-step
/// displacement reaches <see cref="World.CcdMinSweepDistance"/> are swept
/// along their linear path and rolled back to their first-touching pose.
/// Velocity is left untouched so the normal solver handles stop/bounce and
/// restitution unchanged. See DESIGN.md "M4e1 — CCD".
/// </summary>
public partial class World
{
    /// <summary>Bisection refinement steps; resolution ≈ bracket / 4096 of a step.</summary>
    private const int CcdIterations = 12;

    /// <summary>
    /// Samples inside the AABB sweep window before bisecting. All engine
    /// shapes are convex, so the overlap-in-time set of a fixture pair is a
    /// single interval; sampling brackets it (the AABB window is at most the
    /// mover/target extent wider than the overlap interval) and bisection
    /// converges to the interval's start.
    /// </summary>
    private const int CcdSamples = 8;

    private readonly List<Body> _ccdCandidates = new();
    private readonly List<Body> _ccdTouchingAtStart = new();
    private readonly List<Fixture> _ccdMoverFixtures = new();
    private readonly List<Fixture> _ccdTargetFixtures = new();

    /// <summary>
    /// Sweeps fast bodies and clamps them to their first-touching pose.
    /// Returns true if any body was clamped (the caller then rebuilds the
    /// broadphase so the clamped pairs are proposed).
    /// </summary>
    private bool SweepFastBodies(float dt)
    {
        bool anyClamped = false;
        float minSweep = CcdMinSweepDistance;

        foreach (var body in _bodies)
        {
            if (body.Type != BodyType.Dynamic || !body.Enabled || body.IsSleeping) continue;
            if (body.Fixtures.Count == 0) continue;

            Vec2 displacement = body.LinearVelocity * dt;
            if (displacement.LengthSquared() <= 0f) continue;
            if (displacement.LengthSquared() < minSweep * minSweep) continue;

            // Swept AABB = union of the current AABB and the AABB at the end
            // of the step (angle is constant during a linear sweep, so
            // translating the AABB is exact for the end pose).
            var aabb = body.WorldAabb;
            var swept = new Aabb(aabb.Min, aabb.Max);
            if (displacement.X > 0f) swept.Max.X += displacement.X; else swept.Min.X += displacement.X;
            if (displacement.Y > 0f) swept.Max.Y += displacement.Y; else swept.Min.Y += displacement.Y;

            _ccdCandidates.Clear();
            if (!_broadphase.QueryAabb(swept, _ccdCandidates)) continue; // pathological sweep: skip

            if (!FindFirstTouchTime(body, displacement, out float toi)) continue;

            // Roll back to the first-touching pose. The internal setter (not
            // SetTransform) keeps PreviousTransform pre-move for render
            // interpolation and does not touch sleeping state. Velocity is
            // untouched: the solver's restitution target still sees the
            // approach speed. Residual penetration is ≤ the bisection
            // resolution (sub-millimetre at 120 m/s), around LinearSlop.
            body.Position += displacement * toi;
            body.RefreshWorldAabb();
            anyClamped = true;
        }

        return anyClamped;
    }

    /// <summary>
    /// Finds the earliest time t ∈ [0, 1) at which <paramref name="body"/>
    /// (displacing by <paramref name="displacement"/>) first overlaps any
    /// candidate. Candidates already overlapping at t = 0 are skipped
    /// individually (the cached contact and solver own those pairs) but do
    /// not veto the rest of the sweep — a body resting on the ground must
    /// still be swept against a wall further along its path. Returns false
    /// when no overlap is found within the sweep.
    /// </summary>
    private bool FindFirstTouchTime(Body body, Vec2 displacement, out float toi)
    {
        toi = 1f;
        _ccdTouchingAtStart.Clear();

        // Pass 1: mark candidates that already overlap at t = 0 — the normal
        // pipeline resolves those penetrations this step, so they are excluded
        // from the sweep (exact touching counts as overlap: SAT keeps
        // separation == 0 contact points).
        foreach (var target in _ccdCandidates)
        {
            if (!CcdPairsAllowed(body, target)) continue;
            if (CcdOverlaps(body, target, 0f, displacement))
                _ccdTouchingAtStart.Add(target);
        }

        // Pass 2: earliest time-of-impact across the remaining candidates.
        foreach (var target in _ccdCandidates)
        {
            if (!CcdPairsAllowed(body, target)) continue;
            if (_ccdTouchingAtStart.Contains(target)) continue;

            // AABB sweep window: the only times this pair can overlap.
            if (!SweepAabbWindow(body.WorldAabb, displacement, target.WorldAabb,
                    out float winStart, out float winEnd))
                continue;
            winStart = System.Math.Max(winStart, 0f);
            winEnd = System.Math.Min(winEnd, 1f);
            if (winStart >= winEnd) continue;

            // Sample the window, then bisect the first clear→touching bracket.
            // Overlap at the window start itself means first touch is now.
            float candidateToi = float.MaxValue;
            float prevT = winStart;
            for (int s = 0; s <= CcdSamples; s++)
            {
                float t = winStart + (winEnd - winStart) * s / CcdSamples;
                if (CcdOverlaps(body, target, t, displacement))
                {
                    candidateToi = s == 0
                        ? t // AABB entry with actual overlap: nothing earlier is possible
                        : BisectTouchTime(body, target, displacement, prevT, t);
                    break;
                }
                prevT = t;
            }

            if (candidateToi < toi) toi = candidateToi;
        }

        return toi < 1f;
    }

    /// <summary>
    /// Bisects the bracket [lo, hi] (clear at lo, touching at hi) for the
    /// earliest overlapping time. Convexity guarantees the overlap set is an
    /// interval, so the invariant lo = clear / hi = touching converges to its
    /// start. Returns <paramref name="hi"/>, which always overlaps.
    /// </summary>
    private float BisectTouchTime(Body body, Body target, Vec2 displacement, float lo, float hi)
    {
        for (int i = 0; i < CcdIterations; i++)
        {
            float mid = 0.5f * (lo + hi);
            if (CcdOverlaps(body, target, mid, displacement)) hi = mid;
            else lo = mid;
        }
        return hi;
    }

    /// <summary>
    /// True when any eligible fixture pair of the two bodies overlaps at
    /// sweep time <paramref name="t"/> (0 = current pose, 1 = end pose).
    /// Sensors and one-way fixtures are excluded on both sides (see
    /// <see cref="CcdPairsAllowed"/>).
    /// </summary>
    private bool CcdOverlaps(Body body, Body target, float t, Vec2 displacement)
    {
        var transform = body.GetTransform();
        if (t > 0f) transform.Position += displacement * t;

        _ccdMoverFixtures.Clear();
        foreach (var fixture in body.Fixtures)
        {
            if (!fixture.IsSensor && !fixture.IsOneWay)
                _ccdMoverFixtures.Add(fixture);
        }

        _ccdTargetFixtures.Clear();
        foreach (var fixture in target.Fixtures)
        {
            if (!fixture.IsSensor && !fixture.IsOneWay)
                _ccdTargetFixtures.Add(fixture);
        }

        var targetTransform = target.GetTransform();
        foreach (var fixtureA in _ccdMoverFixtures)
        {
            foreach (var fixtureB in _ccdTargetFixtures)
            {
                if (!fixtureA.ShouldCollide(fixtureB)) continue;
                if (Collision.Collide(fixtureA, transform, fixtureB, targetTransform, out _))
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Side-effect-free CCD variant of the pair rules: both enabled, jointed
    /// pairs excluded, and at least one collidable fixture pair passing
    /// category/mask filtering. Sensors and one-way fixtures never participate
    /// in the sweep (sensors generate no contacts; one-way side semantics are
    /// not representable in a pose rollback — both are documented v1 limits).
    /// Sleeping targets are allowed: the contact wake rule wakes them once the
    /// clamped pair is proposed.
    /// </summary>
    private bool CcdPairsAllowed(Body a, Body b)
    {
        if (!a.Enabled || !b.Enabled) return false;

        int idA = a.Id < b.Id ? a.Id : b.Id;
        int idB = a.Id < b.Id ? b.Id : a.Id;
        if (_jointedPairs.Contains((idA, idB))) return false;

        foreach (var fixtureA in a.Fixtures)
        {
            if (fixtureA.IsSensor || fixtureA.IsOneWay) continue;
            foreach (var fixtureB in b.Fixtures)
            {
                if (fixtureB.IsSensor || fixtureB.IsOneWay) continue;
                if (fixtureA.ShouldCollide(fixtureB)) return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Slab test: the time interval over which the mover AABB (displacing by
    /// <paramref name="displacement"/> over t ∈ [0, 1]) overlaps the target
    /// AABB. False when the intervals never overlap on any axis (including
    /// zero displacement without static overlap).
    /// </summary>
    private static bool SweepAabbWindow(Aabb start, Vec2 displacement, Aabb target,
        out float tEnter, out float tLeave)
    {
        tEnter = 0f;
        tLeave = 1f;

        for (int axis = 0; axis < 2; axis++)
        {
            float p0 = axis == 0 ? start.Min.X : start.Min.Y;
            float p1 = axis == 0 ? start.Max.X : start.Max.Y;
            float b0 = axis == 0 ? target.Min.X : target.Min.Y;
            float b1 = axis == 0 ? target.Max.X : target.Max.Y;
            float d = axis == 0 ? displacement.X : displacement.Y;

            if (d == 0f)
            {
                // Static overlap required on this axis.
                if (p1 < b0 || p0 > b1) return false;
                continue;
            }

            float inv = 1f / d;
            float t0 = (b0 - p1) * inv; // leading edge reaches the target's near face
            float t1 = (b1 - p0) * inv; // trailing edge leaves the target's far face
            if (t0 > t1) (t0, t1) = (t1, t0);

            if (t0 > tEnter) tEnter = t0;
            if (t1 < tLeave) tLeave = t1;
            if (tEnter > tLeave) return false;
        }

        return tLeave >= 0f && tEnter <= 1f;
    }
}