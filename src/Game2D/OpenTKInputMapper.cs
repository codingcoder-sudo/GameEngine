using OpenTKKeys = OpenTK.Windowing.GraphicsLibraryFramework.Keys;
using OpenTKMouseButton = OpenTK.Windowing.GraphicsLibraryFramework.MouseButton;

namespace Game2D;

/// <summary>
/// Maps OpenTK (GLFW) key and mouse button enums onto the engine's
/// platform-neutral <see cref="GameKey"/> / <see cref="MouseButton"/>
/// identities. Pure function; no window or GL context required.
/// <para>
/// <b>Keys</b> map by name: the shared names (letters, digits, F1–F12,
/// navigation, modifiers) are 1:1, and anything without an engine equivalent
/// (punctuation, numpad, Super/Menu, lock keys, F13+) maps to <c>null</c>.
/// <b>Mouse buttons</b> map by value, not name: OpenTK declares
/// <c>Left</c>/<c>Right</c>/<c>Middle</c> as aliases of <c>Button1</c>/<c>2</c>/<c>3</c>
/// (identical values), and for an aliased value <c>ToString()</c> yields the
/// first-declared name (<c>Button1</c>), which would defeat a name lookup. The
/// GLFW button contract is value-stable (0 = Left, 1 = Right, 2 = Middle), so
/// we switch on the value; buttons 3..7 (Button4..8) have no engine equivalent.
/// </para>
/// </summary>
public static class OpenTKInputMapper
{
    /// <summary>Map an OpenTK key, or null when the engine has no equivalent.</summary>
    public static GameKey? MapKey(OpenTKKeys key) =>
        Enum.TryParse(key.ToString(), out GameKey mapped) && mapped != GameKey.None
            ? mapped
            : null;

    /// <summary>Map an OpenTK mouse button by its GLFW value, or null for buttons beyond the engine's three.</summary>
    public static MouseButton? MapMouseButton(OpenTKMouseButton button) => button switch
    {
        (OpenTKMouseButton)0 => MouseButton.Left,   // GLFW_MOUSE_BUTTON_LEFT (a.k.a. Button1)
        (OpenTKMouseButton)1 => MouseButton.Right,  // GLFW_MOUSE_BUTTON_RIGHT (a.k.a. Button2)
        (OpenTKMouseButton)2 => MouseButton.Middle, // GLFW_MOUSE_BUTTON_MIDDLE (a.k.a. Button3)
        _ => null,
    };
}