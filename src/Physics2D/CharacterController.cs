using System;
using Physics2D.Math;
using Physics2D.Shapes;

namespace Physics2D;

/// <summary>
/// Parameters for <see cref="CharacterController"/>. All distances are meters,
/// speeds meters/second. See DESIGN.md for the documented v1 limits (no slope
/// handling, no moving-platform carry, no acceleration model).
/// </summary>
public sealed class CharacterControllerDef
{
    /// <summary>Box width (m).</summary>
    public float Width { get; set; } = 0.8f;

    /// <summary>Box height (m).</summary>
    public float Height { get; set; } = 1.8f;

    /// <summary>Mass per square meter for the auto-created box fixture.</summary>
    public float Density { get; set; } = 1f;

    /// <summary>
    /// Clearance margin kept from obstacles when the controller repositions
    /// the body after a step-up.
    /// </summary>
    public float SkinWidth { get; set; } = 0.02f;

    /// <summary>Maximum ledge height (m) the controller climbs automatically.</summary>
    public float StepHeight { get; set; } = 0.5f;

    /// <summary>Maximum gap (m) below the feet that snap-to-ground closes.</summary>
    public float SnapToGroundDistance { get; set; } = 0.5f;

    /// <summary>Terminal fall speed (m/s).</summary>
    public float MaxFallSpeed { get; set; } = 40f;

    /// <summary>How far below the feet (m) the ground probes reach.</summary>
    public float GroundCheckDistance { get; set; } = 0.1f;
}

/// <summary>
/// Platformer character controller: assists on top of a normal dynamic body
/// with enforced <see cref="Body.FixedRotation"/>. The body carries a real box
/// fixture (auto-created from the def when the body has no fixtures), so walls,
/// floors, crates and one-way platforms are resolved by the regular contact
/// solver; the controller adds only the assists the solver can't do: ground
/// probing, snap-to-ground, step-up and jump gating.
/// <para>
/// Usage: construct once per character, then call <see cref="Move"/> exactly
/// once per fixed step <em>before</em> <see cref="World.Step"/>, and
/// <see cref="Jump"/> when input requests a jump while
/// <see cref="IsGrounded"/>.
/// </para>
/// <para>
/// v1 limits (documented in DESIGN.md): no slope handling, no coyote time /
/// jump buffering, no moving-platform carry, horizontal control is direct
/// velocity (acceleration/friction are game-side), and the step-up ceiling
/// check is a single probe at the landing spot rather than a full sweep.
/// </para>
/// </summary>
public class CharacterController
{
    // Probe geometry (meters), tuned around the default 0.8 x 1.8 box.
    private const float FootProbeHeight = 0.1f; // probes start this far above the feet
    private const float StepProbeReach = 0.2f;  // forward ray reaches this far past the body edge
    private const float MinRise = 0.02f;        // ignore lips smaller than this
    private const float RiseTolerance = 0.02f;  // slack so a full StepHeight ledge still climbs

    private readonly World _world;
    private readonly Body _body;
    private readonly CharacterControllerDef _def;
    private readonly float _halfWidth;
    private readonly float _halfHeight;

    private bool _grounded;
    private bool _wasGrounded;
    private Fixture? _groundFixture;

    public CharacterController(World world, Body body, CharacterControllerDef? def = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(body);

        if (def is { Width: <= 0f } or { Height: <= 0f })
            throw new ArgumentOutOfRangeException(nameof(def), "Width and Height must be positive.");

        _world = world;
        _body = body;
        _def = def ?? new CharacterControllerDef();
        _halfWidth = _def.Width * 0.5f;
        _halfHeight = _def.Height * 0.5f;

        if (body.Fixtures.Count == 0)
        {
            body.CreateFixture(BoxShape.Create(new Vec2(_halfWidth, _halfHeight)),
                new FixtureDef { Density = _def.Density });
        }

        _body.FixedRotation = true;
    }

    /// <summary>The body this controller drives.</summary>
    public Body Body => _body;

    /// <summary>True as of the last <see cref="Move"/> call.</summary>
    public bool IsGrounded => _grounded;

    /// <summary>The fixture supporting the character as of the last Move, if any.</summary>
    public Fixture? GroundFixture => _groundFixture;

    /// <summary>
    /// Drives the character for this step: wakes the body, sets the horizontal
    /// velocity directly, clamps the fall speed, then runs the ground probe,
    /// snap-to-ground and step-up assists. Call once per fixed step before
    /// <see cref="World.Step"/>.
    /// </summary>
    public void Move(Vec2 desiredVelocity)
    {
        _body.WakeUp();

        var velocity = _body.LinearVelocity;
        velocity.X = desiredVelocity.X;
        if (velocity.Y < -_def.MaxFallSpeed)
            velocity.Y = -_def.MaxFallSpeed;
        _body.LinearVelocity = velocity;

        ProbeGround();

        // Snap-to-ground only on the transition from grounded to airborne
        // while falling; a long fall keeps falling (and lands via the solver).
        if (!_grounded && _wasGrounded && velocity.Y <= 0f)
            TrySnapToGround();

        if (_grounded && System.Math.Abs(velocity.X) > 0.01f)
            TryStepUp();

        _wasGrounded = _grounded;
    }

    /// <summary>
    /// Sets the vertical velocity when grounded; a no-op in mid-air (no coyote
    /// time or jump buffering in v1).
    /// </summary>
    public void Jump(float verticalSpeed)
    {
        if (!_grounded) return;

        _body.WakeUp();
        var velocity = _body.LinearVelocity;
        velocity.Y = verticalSpeed;
        _body.LinearVelocity = velocity;
    }

    // Raycasts skip sensors and disabled bodies already; the filter only
    // excludes the character's own fixtures. Rays starting inside a shape
    // miss that shape only, so probes cast from inside the character's box
    // still see the world around it.
    private bool NotSelf(Fixture fixture) => fixture.Body != _body;

    private void ProbeGround()
    {
        _grounded = false;
        _groundFixture = null;

        float feetY = _body.Position.Y - _halfHeight;
        float probeY = feetY + FootProbeHeight;
        float length = _def.GroundCheckDistance + FootProbeHeight;
        float offset = System.Math.Max(0f, _halfWidth - 0.1f);

        for (int i = -1; i <= 1; i++)
        {
            if (_world.Raycast(new Vec2(_body.Position.X + i * offset, probeY),
                    new Vec2(0f, -length), out var hit, NotSelf))
            {
                _grounded = true;
                _groundFixture = hit.Fixture;
                return;
            }
        }
    }

    private void TrySnapToGround()
    {
        float feetY = _body.Position.Y - _halfHeight;
        float length = _def.SnapToGroundDistance + FootProbeHeight;

        if (_world.Raycast(new Vec2(_body.Position.X, feetY + FootProbeHeight),
                new Vec2(0f, -length), out var hit, NotSelf))
        {
            _body.SetTransform(new Vec2(_body.Position.X, hit.Point.Y + _halfHeight), 0f);
            _grounded = true;
            _groundFixture = hit.Fixture;
            var velocity = _body.LinearVelocity;
            velocity.Y = 0f;
            _body.LinearVelocity = velocity;
        }
    }

    private void TryStepUp()
    {
        float vx = _body.LinearVelocity.X;
        float sign = vx > 0f ? 1f : -1f;
        float feetY = _body.Position.Y - _halfHeight;
        float headY = _body.Position.Y + _halfHeight;
        float forwardLength = _halfWidth + StepProbeReach;

        // 1) Does a vertical face block the path at foot level? (Cast from
        // the body center so the origin stays outside the obstacle even when
        // the body rests against it with slop penetration.)
        if (!_world.Raycast(new Vec2(_body.Position.X, feetY + FootProbeHeight),
                new Vec2(sign * forwardLength, 0f), out var forward, NotSelf))
        {
            return;
        }

        float faceX = forward.Point.X;
        float landingX = faceX + sign * (_halfWidth + _def.SkinWidth);

        // 2) Headroom at the landing spot for the lifted body?
        if (_world.Raycast(new Vec2(landingX, headY + 0.05f),
                new Vec2(0f, _def.StepHeight + 0.1f), out _, NotSelf))
        {
            return; // ceiling cancels the lift
        }

        // 3) A landing surface within StepHeight above the feet? The probe
        // starts above the maximum landing height so it never starts inside
        // the obstacle.
        float dropOriginY = feetY + _def.StepHeight + 0.05f;
        if (!_world.Raycast(new Vec2(landingX, dropOriginY),
                new Vec2(0f, -(_def.StepHeight + 0.25f)), out var down, NotSelf))
        {
            return;
        }

        float rise = down.Point.Y - feetY;
        if (rise <= MinRise || rise > _def.StepHeight + RiseTolerance)
            return;

        _body.SetTransform(new Vec2(landingX, down.Point.Y + _halfHeight), 0f);
        var velocity = _body.LinearVelocity;
        velocity.Y = 0f;
        _body.LinearVelocity = velocity;
    }
}