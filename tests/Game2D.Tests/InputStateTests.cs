using Physics2D.Math;
using Xunit;

namespace Game2D.Tests;

/// <summary>
/// InputState: engine-owned input snapshot (held/pressed/released per key and
/// mouse button, mouse position, wheel delta). The GL layer feeds it from
/// OpenTK later; these tests drive it directly. EndFrame clears the
/// edge-triggered state (pressed/released/wheel), never the held state.
/// </summary>
public class InputStateTests
{
    [Fact]
    public void Key_pressed_when_it_goes_down_and_stops_next_frame()
    {
        var input = new InputState();

        input.SetKeyHeld(GameKey.Space, true);
        Assert.True(input.IsHeld(GameKey.Space));
        Assert.True(input.WasPressed(GameKey.Space));
        Assert.False(input.WasReleased(GameKey.Space));

        input.EndFrame();
        Assert.True(input.IsHeld(GameKey.Space));    // still held
        Assert.False(input.WasPressed(GameKey.Space)); // edge consumed
        Assert.False(input.WasReleased(GameKey.Space));
    }

    [Fact]
    public void Holding_across_frames_does_not_retrigger_pressed()
    {
        var input = new InputState();
        input.SetKeyHeld(GameKey.A, true);
        input.EndFrame();

        input.EndFrame(); // still held, no new edge
        Assert.True(input.IsHeld(GameKey.A));
        Assert.False(input.WasPressed(GameKey.A));
    }

    [Fact]
    public void Key_released_when_it_goes_up()
    {
        var input = new InputState();
        input.SetKeyHeld(GameKey.A, true);
        input.EndFrame();

        input.SetKeyHeld(GameKey.A, false);
        Assert.False(input.IsHeld(GameKey.A));
        Assert.True(input.WasReleased(GameKey.A));

        input.EndFrame();
        Assert.False(input.WasReleased(GameKey.A));
    }

    [Fact]
    public void Releasing_a_key_that_was_never_held_is_a_noop()
    {
        var input = new InputState();
        input.SetKeyHeld(GameKey.B, false);
        Assert.False(input.IsHeld(GameKey.B));
        Assert.False(input.WasReleased(GameKey.B));
        Assert.False(input.WasPressed(GameKey.B));
    }

    [Fact]
    public void Keys_are_independent()
    {
        var input = new InputState();
        input.SetKeyHeld(GameKey.A, true);
        input.SetKeyHeld(GameKey.D, true);
        input.EndFrame();
        input.SetKeyHeld(GameKey.A, false);

        Assert.False(input.IsHeld(GameKey.A));
        Assert.True(input.WasReleased(GameKey.A));
        Assert.True(input.IsHeld(GameKey.D));
        Assert.False(input.WasPressed(GameKey.D)); // pressed edge was consumed last EndFrame
    }

    [Fact]
    public void Mouse_button_uses_the_same_edge_semantics()
    {
        var input = new InputState();
        input.SetMouseButtonDown(MouseButton.Left, true);
        Assert.True(input.IsMouseDown(MouseButton.Left));
        Assert.True(input.WasMousePressed(MouseButton.Left));

        input.EndFrame();
        Assert.False(input.WasMousePressed(MouseButton.Left));
        Assert.True(input.IsMouseDown(MouseButton.Left));

        input.SetMouseButtonDown(MouseButton.Left, false);
        Assert.True(input.WasMouseReleased(MouseButton.Left));
    }

    [Fact]
    public void Mouse_position_is_stored_as_window_pixels()
    {
        var input = new InputState();
        input.SetMousePosition(new Vec2(123.5f, 42f));
        Assert.Equal(new Vec2(123.5f, 42f), input.MousePosition);
    }

    [Fact]
    public void Wheel_delta_accumulates_and_resets_each_frame()
    {
        var input = new InputState();
        input.AddWheelDelta(1.5f);
        input.AddWheelDelta(-0.5f);
        Assert.Equal(1f, input.WheelDelta, 4);

        input.EndFrame();
        Assert.Equal(0f, input.WheelDelta);
    }

    [Fact]
    public void Unknown_keys_report_not_held()
    {
        var input = new InputState();
        Assert.False(input.IsHeld(GameKey.F12));
        Assert.False(input.WasPressed(GameKey.F12));
    }
}