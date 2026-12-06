namespace Game2D;

/// <summary>
/// Engine-owned key identities. The GL layer maps OpenTK keys onto these in
/// the integration milestone; gameplay code never sees platform key codes.
/// </summary>
public enum GameKey
{
    None = 0,

    // Letters
    A, B, C, D, E, F, G, H, I, J, K, L, M,
    N, O, P, Q, R, S, T, U, V, W, X, Y, Z,

    // Digits
    D0, D1, D2, D3, D4, D5, D6, D7, D8, D9,

    // Function keys
    F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12,

    // Navigation / editing
    Up, Down, Left, Right,
    Space, Enter, Escape, Tab, Backspace, Delete,
    Home, End, PageUp, PageDown, Insert,

    // Modifiers
    LeftShift, RightShift, LeftControl, RightControl, LeftAlt, RightAlt,
}