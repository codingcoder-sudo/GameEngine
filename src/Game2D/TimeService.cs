using Physics2D;

namespace Game2D;

/// <summary>
/// The engine clock: clamps raw frame deltas, accumulates them, and reports how
/// many fixed steps the current frame owes. The game loop runs <see cref="StepsThisFrame"/>
/// fixed updates per frame, then draws once at the display's variable rate.
/// <para>
/// The clamp convention matches <see cref="World.MaxFrameTime"/>: deltas larger
/// than the clamp are treated as the clamp (a hitch drops its surplus instead
/// of queueing hundreds of catch-up steps). Non-positive deltas are ignored
/// entirely.
/// </para>
/// </summary>
public sealed class TimeService
{
    /// <summary>Maximum frame delta (s) honored in one update; the rest is dropped.</summary>
    public float MaxFrameTime { get; set; } = 0.25f;

    /// <summary>Fixed timestep (s) each update consumes. Defaults to the physics world's step.</summary>
    public float FixedDeltaTime { get; private set; } = new World().FixedTimeStep;

    /// <summary>Total simulated time (s) since the service was created, counting clamped deltas only.</summary>
    public float Elapsed { get; private set; }

    /// <summary>The clamped delta of the most recent <see cref="Update"/> call (s).</summary>
    public float DeltaTime { get; private set; }

    /// <summary>Fixed steps the most recent <see cref="Update"/> call owes this frame.</summary>
    public int StepsThisFrame { get; private set; }

    private float _accumulator;

    /// <summary>
    /// Feed one raw frame delta (s). After this call, run the fixed update
    /// <see cref="StepsThisFrame"/> times, each with <see cref="FixedDeltaTime"/>.
    /// </summary>
    public void Update(float rawDelta)
    {
        DeltaTime = 0f;
        StepsThisFrame = 0;

        if (rawDelta <= 0f) return;
        if (rawDelta > MaxFrameTime) rawDelta = MaxFrameTime;

        DeltaTime = rawDelta;
        Elapsed += rawDelta;
        _accumulator += rawDelta;

        while (_accumulator >= FixedDeltaTime)
        {
            StepsThisFrame++;
            _accumulator -= FixedDeltaTime;
        }
    }
}