using Physics2D;
using Physics2D.Math;

namespace Game2D;

/// <summary>
/// Mouse grab-and-drag for physics bodies, implemented as velocity steering
/// in the game layer (deliberately <em>not</em> a Physics2D joint): each
/// fixed step, before <see cref="World.Step"/>, the grabbed body's
/// <see cref="Body.LinearVelocity"/> is set toward the cursor at a speed
/// proportional to the offset (<see cref="Gain"/>), clamped to
/// <see cref="MaxSpeed"/>, and zeroed inside <see cref="DeadZone"/> to stop
/// jitter. <see cref="Release"/> leaves the velocity untouched, so letting go
/// mid-drag flings the body naturally.
/// <para>
/// <see cref="TryGrab"/> hit-tests through <see cref="World.QueryPoint"/> and
/// accepts dynamic and kinematic bodies with non-sensor fixtures; static
/// bodies (ground, walls) and sensors are rejected. When several bodies
/// overlap the cursor, the first in body (creation) order wins. A grab while
/// already grabbing replaces the current target.
/// </para>
/// <para>
/// Usage per fixed step while <see cref="IsGrabbing"/>:
/// <c>grab.Update(cursorWorldPos); world.Step(dt);</c>. The cursor position
/// is world-space meters — convert screen pixels via
/// <see cref="Camera.ScreenToWorld"/> first.
/// </para>
/// </summary>
public sealed class MouseGrab
{
    /// <summary>Steering stiffness (1/s): desired speed equals offset × Gain.</summary>
    public float Gain { get; set; } = 15f;

    /// <summary>Maximum steering speed (m/s).</summary>
    public float MaxSpeed { get; set; } = 20f;

    /// <summary>Within this distance (m) of the cursor the body is stopped (anti-jitter).</summary>
    public float DeadZone { get; set; } = 0.05f;

    private Body? _body;

    /// <summary>True while a body is held.</summary>
    public bool IsGrabbing => _body is not null;

    /// <summary>The held body, or null when not grabbing.</summary>
    public Body? GrabbedBody => _body;

    /// <summary>
    /// Start dragging the first grabbable body under <paramref name="worldPoint"/>.
    /// Returns false when nothing grabbable is there (state unchanged).
    /// </summary>
    public bool TryGrab(World world, Vec2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(world);

        var hits = world.QueryPoint(
            worldPoint,
            fixture => fixture.Body.Type != BodyType.Static && !fixture.IsSensor);
        if (hits.Count == 0) return false;

        _body = hits[0].Body;
        _body.WakeUp();
        return true;
    }

    /// <summary>
    /// Let go. The body keeps its current velocity (fling). No-op when not grabbing.
    /// </summary>
    public void Release() => _body = null;

    /// <summary>
    /// Steer the grabbed body toward <paramref name="cursorWorldPos"/>. Call
    /// once per fixed step, before <see cref="World.Step"/>. No-op when not
    /// grabbing; auto-releases if the grabbed body was disabled.
    /// </summary>
    public void Update(Vec2 cursorWorldPos)
    {
        var body = _body;
        if (body is null) return;

        if (!body.Enabled)
        {
            _body = null;
            return;
        }

        var offset = cursorWorldPos - body.Position;
        if (offset.LengthSquared() <= DeadZone * DeadZone)
        {
            body.LinearVelocity = Vec2.Zero;
            return;
        }

        // Sleeping bodies are skipped by integration; steering must wake them.
        body.WakeUp();

        var desired = offset * Gain;
        var speed = desired.Length();
        if (speed > MaxSpeed) desired *= MaxSpeed / speed;
        body.LinearVelocity = desired;
    }
}