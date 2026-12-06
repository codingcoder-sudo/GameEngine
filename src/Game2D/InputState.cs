using Physics2D.Math;

namespace Game2D;

/// <summary>
/// Engine-owned input snapshot: held/pressed/released state per key and mouse
/// button, mouse position (window pixels), and per-frame wheel delta.
/// <para>
/// The GL layer feeds this (event- or poll-driven) during the update phase.
/// <see cref="EndFrame"/> clears the edge-triggered state (pressed/released,
/// wheel) but never the held state — call it exactly once per frame, after
/// all consumers have read the edges.
/// </para>
/// </summary>
public sealed class InputState
{
    private readonly HashSet<GameKey> _held = new();
    private readonly HashSet<GameKey> _pressed = new();
    private readonly HashSet<GameKey> _released = new();

    private readonly HashSet<MouseButton> _mouseDown = new();
    private readonly HashSet<MouseButton> _mousePressed = new();
    private readonly HashSet<MouseButton> _mouseReleased = new();

    /// <summary>Mouse position in window pixels (Y-down, origin top-left).</summary>
    public Vec2 MousePosition { get; private set; }

    /// <summary>Accumulated scroll wheel delta since the last <see cref="EndFrame"/>.</summary>
    public float WheelDelta { get; private set; }

    // --- Keyboard ---

    /// <summary>True while the key is down (spanning frames).</summary>
    public bool IsHeld(GameKey key) => _held.Contains(key);

    /// <summary>True only on the frame(s) the key transitioned down.</summary>
    public bool WasPressed(GameKey key) => _pressed.Contains(key);

    /// <summary>True only on the frame(s) the key transitioned up.</summary>
    public bool WasReleased(GameKey key) => _released.Contains(key);

    /// <summary>Feed a key state change (or polled state). Re-reporting the same state is a no-op.</summary>
    public void SetKeyHeld(GameKey key, bool held)
    {
        if (held)
        {
            if (_held.Add(key)) _pressed.Add(key);
        }
        else
        {
            if (_held.Remove(key)) _released.Add(key);
        }
    }

    // --- Mouse ---

    /// <summary>True while the button is down.</summary>
    public bool IsMouseDown(MouseButton button) => _mouseDown.Contains(button);

    /// <summary>True only on the frame(s) the button transitioned down.</summary>
    public bool WasMousePressed(MouseButton button) => _mousePressed.Contains(button);

    /// <summary>True only on the frame(s) the button transitioned up.</summary>
    public bool WasMouseReleased(MouseButton button) => _mouseReleased.Contains(button);

    /// <summary>Feed a mouse button state change (or polled state).</summary>
    public void SetMouseButtonDown(MouseButton button, bool down)
    {
        if (down)
        {
            if (_mouseDown.Add(button)) _mousePressed.Add(button);
        }
        else
        {
            if (_mouseDown.Remove(button)) _mouseReleased.Add(button);
        }
    }

    /// <summary>Set the mouse position in window pixels.</summary>
    public void SetMousePosition(Vec2 position) => MousePosition = position;

    /// <summary>Accumulate scroll wheel delta (positive = scroll up/away).</summary>
    public void AddWheelDelta(float delta) => WheelDelta += delta;

    // --- Frame boundary ---

    /// <summary>Clear edge-triggered state and wheel delta. Call once per frame after consumers read.</summary>
    public void EndFrame()
    {
        _pressed.Clear();
        _released.Clear();
        _mousePressed.Clear();
        _mouseReleased.Clear();
        WheelDelta = 0f;
    }
}