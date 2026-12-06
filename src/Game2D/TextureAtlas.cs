using Physics2D.Math;

namespace Game2D;

/// <summary>A named pixel rectangle inside an atlas texture.</summary>
/// <param name="X">Left edge in pixels.</param>
/// <param name="Y">Top edge in pixels.</param>
/// <param name="Width">Region width in pixels.</param>
/// <param name="Height">Region height in pixels.</param>
public readonly record struct TextureRegion(int X, int Y, int Width, int Height);

/// <summary>
/// Named pixel regions inside one texture (a sprite sheet), plus the UV
/// conversion the GL layer needs. Pure data — uploading the texture itself is
/// the graphics milestone's job.
/// </summary>
public sealed class TextureAtlas
{
    private readonly Dictionary<string, TextureRegion> _regions = new();

    /// <summary>Atlas texture width in pixels.</summary>
    public int WidthPixels { get; }

    /// <summary>Atlas texture height in pixels.</summary>
    public int HeightPixels { get; }

    /// <summary>Number of named regions.</summary>
    public int RegionCount => _regions.Count;

    public TextureAtlas(int widthPixels, int heightPixels)
    {
        if (widthPixels <= 0) throw new ArgumentOutOfRangeException(nameof(widthPixels));
        if (heightPixels <= 0) throw new ArgumentOutOfRangeException(nameof(heightPixels));
        WidthPixels = widthPixels;
        HeightPixels = heightPixels;
    }

    /// <summary>Add a named region. Throws on duplicate names or regions outside the atlas.</summary>
    public void AddRegion(string name, int x, int y, int width, int height)
    {
        if (string.IsNullOrEmpty(name)) throw new ArgumentException("Region name must not be empty.", nameof(name));
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        if (x < 0 || y < 0 || x + width > WidthPixels || y + height > HeightPixels)
            throw new ArgumentOutOfRangeException(nameof(x), "Region does not fit inside the atlas.");

        if (!_regions.TryAdd(name, new TextureRegion(x, y, width, height)))
            throw new ArgumentException($"Region '{name}' already exists.", nameof(name));
    }

    /// <summary>Look up a region by name.</summary>
    public bool TryGetRegion(string name, out TextureRegion region) => _regions.TryGetValue(name, out region);

    /// <summary>
    /// Region as UV bounds (u right, v down — matching how the atlas PNG is
    /// laid out). Nearest sampling makes edge-exact UVs safe for pixel art.
    /// </summary>
    public (Vec2 Min, Vec2 Max) GetRegionUv(string name)
    {
        if (!_regions.TryGetValue(name, out var r))
            throw new KeyNotFoundException($"Atlas region '{name}' not found.");

        return (
            new Vec2((float)r.X / WidthPixels, (float)r.Y / HeightPixels),
            new Vec2((float)(r.X + r.Width) / WidthPixels, (float)(r.Y + r.Height) / HeightPixels));
    }
}