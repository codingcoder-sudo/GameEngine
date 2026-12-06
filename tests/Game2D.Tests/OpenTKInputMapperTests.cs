using OpenTKKeys = OpenTK.Windowing.GraphicsLibraryFramework.Keys;
using OpenTKMouseButton = OpenTK.Windowing.GraphicsLibraryFramework.MouseButton;

namespace Game2D.Tests;

/// <summary>
/// The OpenTK (GLFW) key/button enums must map onto the engine's
/// platform-neutral identities; anything without an engine equivalent maps
/// to null so the wiring can ignore it.
/// </summary>
public class OpenTKInputMapperTests
{
    // --- Letters / digits / function keys: names are shared, mapped 1:1 ---

    [Fact]
    public void MapKey_MapsAllLetters()
    {
        for (OpenTKKeys key = OpenTKKeys.A; key <= OpenTKKeys.Z; key++)
        {
            GameKey? mapped = OpenTKInputMapper.MapKey(key);
            Assert.NotNull(mapped);
            Assert.Equal(key.ToString(), mapped.Value.ToString());
        }
    }

    [Fact]
    public void MapKey_MapsAllDigits()
    {
        for (OpenTKKeys key = OpenTKKeys.D0; key <= OpenTKKeys.D9; key++)
        {
            GameKey? mapped = OpenTKInputMapper.MapKey(key);
            Assert.NotNull(mapped);
            Assert.Equal(key.ToString(), mapped.Value.ToString());
        }
    }

    [Fact]
    public void MapKey_MapsF1ThroughF12()
    {
        for (OpenTKKeys key = OpenTKKeys.F1; key <= OpenTKKeys.F12; key++)
        {
            GameKey? mapped = OpenTKInputMapper.MapKey(key);
            Assert.NotNull(mapped);
            Assert.Equal(key.ToString(), mapped.Value.ToString());
        }
    }

    // --- Special keys with shared names ---

    public static TheoryData<OpenTKKeys, GameKey> SpecialKeyMappings => new()
    {
        { OpenTKKeys.Up, GameKey.Up },
        { OpenTKKeys.Down, GameKey.Down },
        { OpenTKKeys.Left, GameKey.Left },
        { OpenTKKeys.Right, GameKey.Right },
        { OpenTKKeys.Space, GameKey.Space },
        { OpenTKKeys.Enter, GameKey.Enter },
        { OpenTKKeys.Escape, GameKey.Escape },
        { OpenTKKeys.Tab, GameKey.Tab },
        { OpenTKKeys.Backspace, GameKey.Backspace },
        { OpenTKKeys.Insert, GameKey.Insert },
        { OpenTKKeys.Delete, GameKey.Delete },
        { OpenTKKeys.Home, GameKey.Home },
        { OpenTKKeys.End, GameKey.End },
        { OpenTKKeys.PageUp, GameKey.PageUp },
        { OpenTKKeys.PageDown, GameKey.PageDown },
        { OpenTKKeys.LeftShift, GameKey.LeftShift },
        { OpenTKKeys.RightShift, GameKey.RightShift },
        { OpenTKKeys.LeftControl, GameKey.LeftControl },
        { OpenTKKeys.RightControl, GameKey.RightControl },
        { OpenTKKeys.LeftAlt, GameKey.LeftAlt },
        { OpenTKKeys.RightAlt, GameKey.RightAlt },
    };

    [Theory, MemberData(nameof(SpecialKeyMappings))]
    public void MapKey_MapsSpecialKeys(OpenTKKeys key, GameKey expected) =>
        Assert.Equal(expected, OpenTKInputMapper.MapKey(key));

    // --- Keys with no engine equivalent: punctuation, numpad, Super/Menu,
    //     lock keys, F13+, misc — all must map to null ---

    public static TheoryData<OpenTKKeys> UnmappedKeys => new()
    {
        OpenTKKeys.Apostrophe, OpenTKKeys.Comma, OpenTKKeys.Minus, OpenTKKeys.Period,
        OpenTKKeys.Slash, OpenTKKeys.Semicolon, OpenTKKeys.Equal, OpenTKKeys.LeftBracket,
        OpenTKKeys.Backslash, OpenTKKeys.RightBracket, OpenTKKeys.GraveAccent,
        OpenTKKeys.CapsLock, OpenTKKeys.NumLock, OpenTKKeys.ScrollLock,
        OpenTKKeys.PrintScreen, OpenTKKeys.Pause,
        OpenTKKeys.F13, OpenTKKeys.F20, OpenTKKeys.F25,
        OpenTKKeys.KeyPad0, OpenTKKeys.KeyPad5, OpenTKKeys.KeyPadDecimal,
        OpenTKKeys.KeyPadDivide, OpenTKKeys.KeyPadMultiply, OpenTKKeys.KeyPadSubtract,
        OpenTKKeys.KeyPadAdd, OpenTKKeys.KeyPadEnter, OpenTKKeys.KeyPadEqual,
        OpenTKKeys.LeftSuper, OpenTKKeys.RightSuper, OpenTKKeys.Menu,
        OpenTKKeys.Unknown, OpenTKKeys.LastKey,
    };

    [Theory, MemberData(nameof(UnmappedKeys))]
    public void MapKey_UnmappedKeysReturnNull(OpenTKKeys key) =>
        Assert.Null(OpenTKInputMapper.MapKey(key));

    // --- Mouse buttons ---

    [Theory]
    [InlineData(OpenTKMouseButton.Left, MouseButton.Left)]
    [InlineData(OpenTKMouseButton.Right, MouseButton.Right)]
    [InlineData(OpenTKMouseButton.Middle, MouseButton.Middle)]
    public void MapMouseButton_MapsPrimaryButtons(OpenTKMouseButton button, MouseButton expected) =>
        Assert.Equal(expected, OpenTKInputMapper.MapMouseButton(button));

    // OpenTK declares Button1/2/3 as aliases of Left/Right/Middle (identical values).
    // The mapper keys off the GLFW value contract (0/1/2), so the aliases map too.
    [Theory]
    [InlineData(OpenTKMouseButton.Button1, MouseButton.Left)]
    [InlineData(OpenTKMouseButton.Button2, MouseButton.Right)]
    [InlineData(OpenTKMouseButton.Button3, MouseButton.Middle)]
    public void MapMouseButton_AliasNamesMapToPrimaryButtons(OpenTKMouseButton button, MouseButton expected) =>
        Assert.Equal(expected, OpenTKInputMapper.MapMouseButton(button));

    // Genuine extra buttons (GLFW values 3..7) have no engine equivalent.
    [Theory]
    [InlineData(OpenTKMouseButton.Button4)]
    [InlineData(OpenTKMouseButton.Button5)]
    [InlineData(OpenTKMouseButton.Button6)]
    [InlineData(OpenTKMouseButton.Button7)]
    [InlineData(OpenTKMouseButton.Button8)] // == Last (value 7)
    public void MapMouseButton_ExtraButtonsReturnNull(OpenTKMouseButton button) =>
        Assert.Null(OpenTKInputMapper.MapMouseButton(button));
}