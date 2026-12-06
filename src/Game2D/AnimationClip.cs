namespace Game2D;

/// <summary>
/// A timed sequence of atlas regions: the frame list plus playback rate.
/// Pure data; <see cref="SpriteAnimator"/> consumes it.
/// </summary>
public sealed class AnimationClip
{
    /// <summary>Clip name (for multi-clip atlases / debugging).</summary>
    public string Name { get; set; } = "";

    /// <summary>Atlas region names, in playback order. Empty clips are inert.</summary>
    public IReadOnlyList<string> FrameRegions { get; set; } = Array.Empty<string>();

    /// <summary>Playback rate. Values &lt;= 0 freeze the clip on its first frame.</summary>
    public float FramesPerSecond { get; set; } = 8f;

    /// <summary>When true, playback wraps around; otherwise it holds the last frame.</summary>
    public bool Loop { get; set; } = true;

    /// <summary>Seconds per frame (infinite when <see cref="FramesPerSecond"/> is not positive).</summary>
    public float FrameDuration => FramesPerSecond > 0f ? 1f / FramesPerSecond : float.PositiveInfinity;

    /// <summary>Total clip duration in seconds.</summary>
    public float Duration => FrameRegions.Count * FrameDuration;
}