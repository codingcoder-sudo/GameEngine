using Physics2D;
using Xunit;

namespace Game2D.Tests;

/// <summary>
/// The engine clock: clamps raw frame deltas, accumulates them, and reports
/// how many fixed steps this frame owes. The engine loop runs FixedUpdate
/// StepsThisFrame times per frame, then draws once (variable rate).
/// </summary>
public class TimeServiceTests
{
    private static readonly float Fdt = 1f / 60f;

    [Fact]
    public void Starts_empty()
    {
        var time = new TimeService();
        Assert.Equal(0f, time.Elapsed);
        Assert.Equal(0f, time.DeltaTime);
        Assert.Equal(0, time.StepsThisFrame);
        Assert.Equal(Fdt, time.FixedDeltaTime);
    }

    [Fact]
    public void FixedDeltaTime_matches_the_physics_world()
    {
        var time = new TimeService();
        Assert.Equal(new World().FixedTimeStep, time.FixedDeltaTime);
    }

    [Fact]
    public void One_step_per_frame_at_60fps()
    {
        var time = new TimeService();
        for (int i = 0; i < 60; i++)
        {
            time.Update(Fdt);
            Assert.Equal(1, time.StepsThisFrame);
        }
        Assert.Equal(1f, time.Elapsed, 3);
    }

    [Fact]
    public void Two_steps_at_30fps()
    {
        var time = new TimeService();
        time.Update(1f / 30f);
        Assert.Equal(2, time.StepsThisFrame);
    }

    [Fact]
    public void Remainder_carries_into_the_next_frame()
    {
        var time = new TimeService();

        time.Update(0.02f); // 1.2 steps' worth
        Assert.Equal(1, time.StepsThisFrame);

        time.Update(0.005f); // +0.3 steps: still short of one
        Assert.Equal(0, time.StepsThisFrame);

        time.Update(Fdt); // remainder 0.0033 + 0.0167 = 0.025 -> one step
        Assert.Equal(1, time.StepsThisFrame);
    }

    [Fact]
    public void Elapsed_accumulates_the_clamped_delta()
    {
        var time = new TimeService();
        time.Update(0.1f);
        time.Update(0.1f);
        Assert.Equal(0.2f, time.Elapsed, 4);
    }

    [Fact]
    public void Huge_deltas_are_clamped_to_MaxFrameTime()
    {
        var time = new TimeService();
        time.Update(5f); // a 5-second hitch
        Assert.Equal(0.25f, time.DeltaTime);
        Assert.Equal(15, time.StepsThisFrame); // 0.25 s = 15 x 1/60
        Assert.Equal(0.25f, time.Elapsed, 4);

        time.Update(0f);
        Assert.Equal(0, time.StepsThisFrame); // the debt was dropped, not queued
    }

    [Fact]
    public void MaxFrameTime_is_configurable()
    {
        var time = new TimeService { MaxFrameTime = 0.1f };
        time.Update(5f);
        Assert.Equal(0.1f, time.DeltaTime);
        Assert.Equal(6, time.StepsThisFrame); // 0.1 s = 6 x 1/60
    }

    [Fact]
    public void Non_positive_deltas_are_ignored()
    {
        var time = new TimeService();
        time.Update(0.1f);
        time.Update(-1f);
        Assert.Equal(0.1f, time.Elapsed, 4);
        Assert.Equal(0f, time.DeltaTime);
        Assert.Equal(0, time.StepsThisFrame);
    }
}