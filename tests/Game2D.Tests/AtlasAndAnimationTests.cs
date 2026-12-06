using Xunit;

namespace Game2D.Tests;

/// <summary>
/// TextureAtlas: named pixel regions inside one texture, plus UV conversion
/// for the (future) GL upload. Pure data — no GL.
/// </summary>
public class TextureAtlasTests
{
    [Fact]
    public void Regions_are_found_by_name()
    {
        var atlas = new TextureAtlas(64, 32);
        atlas.AddRegion("hero_idle", 0, 0, 16, 16);
        atlas.AddRegion("hero_run", 16, 0, 16, 16);

        Assert.Equal(2, atlas.RegionCount);
        Assert.True(atlas.TryGetRegion("hero_idle", out var idle));
        Assert.Equal((0, 0, 16, 16), (idle.X, idle.Y, idle.Width, idle.Height));
        Assert.False(atlas.TryGetRegion("missing", out _));
    }

    [Fact]
    public void Duplicate_region_names_are_rejected()
    {
        var atlas = new TextureAtlas(64, 32);
        atlas.AddRegion("a", 0, 0, 8, 8);
        Assert.Throws<ArgumentException>(() => atlas.AddRegion("a", 8, 0, 8, 8));
    }

    [Fact]
    public void Uvs_map_pixel_rects_to_texture_space()
    {
        var atlas = new TextureAtlas(64, 32);
        atlas.AddRegion("r", 16, 8, 32, 16);

        var (min, max) = atlas.GetRegionUv("r");

        Assert.Equal(16f / 64f, min.X, 4); // u = x / atlasWidth
        Assert.Equal(8f / 32f, min.Y, 4);  // v = y / atlasHeight (v grows downward in texture space)
        Assert.Equal((16f + 32f) / 64f, max.X, 4);
        Assert.Equal((8f + 16f) / 32f, max.Y, 4);
    }

    [Fact]
    public void Regions_outside_the_atlas_are_rejected()
    {
        var atlas = new TextureAtlas(16, 16);
        Assert.Throws<ArgumentOutOfRangeException>(() => atlas.AddRegion("oob", 8, 8, 16, 16));
    }
}

/// <summary>
/// AnimationClip + SpriteAnimator: frame timing over atlas regions with loop
/// and play/stop semantics. Pure logic — the renderer only reads
/// CurrentRegion.
/// </summary>
public class SpriteAnimatorTests
{
    // 4 frames at 8 fps: each frame lasts 0.125 s, clip duration 0.5 s.
    private static AnimationClip Clip(bool loop = true) => new()
    {
        Name = "run",
        FramesPerSecond = 8f,
        Loop = loop,
        FrameRegions = new[] { "run_0", "run_1", "run_2", "run_3" },
    };

    [Fact]
    public void Starts_on_the_first_frame()
    {
        var animator = new SpriteAnimator(Clip());
        Assert.Equal("run_0", animator.CurrentRegion);
        Assert.Equal(0f, animator.Time, 4);
    }

    [Fact]
    public void Time_advances_frames_at_the_clip_rate()
    {
        var animator = new SpriteAnimator(Clip());

        animator.Update(0.1f); // 0.1 < 0.125: still frame 0
        Assert.Equal("run_0", animator.CurrentRegion);

        animator.Update(0.05f); // t = 0.15 -> frame 1
        Assert.Equal("run_1", animator.CurrentRegion);

        animator.Update(0.5f); // t = 0.65 -> wraps: 0.65 % 0.5 = 0.15 -> frame 1
        Assert.Equal("run_1", animator.CurrentRegion);
    }

    [Fact]
    public void Looping_wraps_around()
    {
        var animator = new SpriteAnimator(Clip());
        animator.Update(0.5f); // exactly one full clip
        Assert.Equal("run_0", animator.CurrentRegion);
        Assert.Equal(0.5f, animator.Time, 4);
    }

    [Fact]
    public void Non_looping_clips_hold_the_last_frame_and_finish()
    {
        var animator = new SpriteAnimator(Clip(loop: false));
        Assert.False(animator.IsFinished);

        animator.Update(0.6f); // past the 0.5 s duration
        Assert.True(animator.IsFinished);
        Assert.Equal("run_3", animator.CurrentRegion);

        animator.Update(1f); // stays put
        Assert.Equal("run_3", animator.CurrentRegion);
    }

    [Fact]
    public void Play_restarts_a_finished_or_other_clip()
    {
        var animator = new SpriteAnimator(Clip(loop: false));
        animator.Update(1f); // finished

        animator.Play();
        Assert.False(animator.IsFinished);
        Assert.Equal("run_0", animator.CurrentRegion);
        Assert.Equal(0f, animator.Time, 4);
    }

    [Fact]
    public void Stop_pauses_time_without_changing_the_frame()
    {
        var animator = new SpriteAnimator(Clip());
        animator.Update(0.15f); // frame 1
        animator.Stop();

        animator.Update(1f); // time must not advance while stopped
        Assert.Equal("run_1", animator.CurrentRegion);
        Assert.Equal(0.15f, animator.Time, 4);
    }

    [Fact]
    public void Empty_clip_is_inert()
    {
        var animator = new SpriteAnimator(new AnimationClip { Name = "empty", FramesPerSecond = 8f });
        Assert.Null(animator.CurrentRegion);
        animator.Update(1f); // must not throw or divide by zero
        Assert.Null(animator.CurrentRegion);
    }

    [Fact]
    public void Zero_fps_is_treated_as_inert()
    {
        var animator = new SpriteAnimator(new AnimationClip
        {
            Name = "slow",
            FramesPerSecond = 0f,
            FrameRegions = new[] { "a", "b" },
        });
        animator.Update(1f);
        Assert.Equal("a", animator.CurrentRegion); // stuck on frame 0, no crash
    }
}