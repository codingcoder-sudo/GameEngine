namespace Game2D;

/// <summary>
/// Plays an <see cref="AnimationClip"/>: advances an internal clock and exposes
/// the atlas region for the current frame. The renderer only reads
/// <see cref="CurrentRegion"/> — timing semantics live here.
/// </summary>
public sealed class SpriteAnimator
{
    private AnimationClip _clip;
    private float _time;
    private bool _playing = true;
    private bool _finished;

    /// <summary>Currently playing clip.</summary>
    public AnimationClip Clip => _clip;

    /// <summary>Playback position within the clip (seconds).</summary>
    public float Time => _time;

    /// <summary>True when a non-looping clip has played past its end.</summary>
    public bool IsFinished => _finished;

    /// <summary>
    /// Atlas region for the current frame, or null for empty/inert clips.
    /// </summary>
    public string? CurrentRegion
    {
        get
        {
            if (_clip.FrameRegions.Count == 0 || _clip.FrameDuration <= 0f)
                return _clip.FrameRegions.Count > 0 ? _clip.FrameRegions[0] : null;

            int frame = _finished
                ? _clip.FrameRegions.Count - 1
                : (int)(_time / _clip.FrameDuration) % _clip.FrameRegions.Count;
            frame = System.Math.Clamp(frame, 0, _clip.FrameRegions.Count - 1);
            return _clip.FrameRegions[frame];
        }
    }

    public SpriteAnimator(AnimationClip clip)
    {
        _clip = clip ?? throw new ArgumentNullException(nameof(clip));
    }

    /// <summary>Advance the clock. No-op while stopped, finished, or the clip is inert.</summary>
    public void Update(float dt)
    {
        if (!_playing || _finished || _clip.FrameRegions.Count == 0 || _clip.FrameDuration <= 0f)
            return;

        _time += dt;

        if (!_clip.Loop && _time >= _clip.Duration)
        {
            _time = _clip.Duration;
            _finished = true;
        }
        // Looping clips: the clock keeps accumulating; CurrentRegion wraps via modulo.
    }

    /// <summary>(Re)start playback from the first frame, swapping clips when given one.</summary>
    public void Play(AnimationClip? clip = null)
    {
        if (clip is not null) _clip = clip;
        _time = 0f;
        _finished = false;
        _playing = true;
    }

    /// <summary>Pause: freeze time without changing the current frame.</summary>
    public void Stop() => _playing = false;
}