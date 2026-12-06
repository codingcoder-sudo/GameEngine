using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Game2D;

/// <summary>
/// A loaded sprite sheet: the <see cref="Texture2D"/> pixels plus the named
/// <see cref="TextureAtlas"/> region map, disposed together. GL upload stays
/// lazy (the render layer calls <see cref="Texture2D.EnsureUploaded"/>), so an
/// asset is safe to load without a GL context.
/// </summary>
public sealed class AtlasAsset : IDisposable
{
    /// <summary>The sheet's pixels (and, once uploaded, its GL texture).</summary>
    public Texture2D Texture { get; }

    /// <summary>Named pixel regions inside the sheet.</summary>
    public TextureAtlas Regions { get; }

    public AtlasAsset(Texture2D texture, TextureAtlas regions)
    {
        Texture = texture;
        Regions = regions;
    }

    public void Dispose() => Texture.Dispose();
}

/// <summary>
/// Loads a sprite sheet image and builds an <see cref="AtlasAsset"/>: decodes to
/// RGBA via ImageSharp, sizes the region map to the image, and lets the caller
/// declare regions. Pure CPU — no GL, no upload.
/// </summary>
public static class TextureAtlasLoader
{
    /// <summary>
    /// Loads a sheet from <paramref name="path"/> (any format ImageSharp
    /// supports) and declares regions via <paramref name="configure"/>.
    /// </summary>
    public static AtlasAsset FromFile(string path, Action<TextureAtlas>? configure = null)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Path must not be empty.", nameof(path));

        using var stream = File.OpenRead(path);
        return FromStream(stream, configure);
    }

    /// <summary>Loads a sheet from a stream and declares regions via <paramref name="configure"/>.</summary>
    public static AtlasAsset FromStream(Stream stream, Action<TextureAtlas>? configure = null)
    {
        if (stream is null) throw new ArgumentNullException(nameof(stream));

        using Image<Rgba32> image = Image.Load<Rgba32>(stream);
        var texture = Texture2D.FromImage(image);
        var atlas = new TextureAtlas(image.Width, image.Height);
        try
        {
            configure?.Invoke(atlas);
            return new AtlasAsset(texture, atlas);
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }
}