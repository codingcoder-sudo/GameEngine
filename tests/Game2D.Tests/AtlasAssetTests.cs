using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace Game2D.Tests;

/// <summary>
/// M4c2: the atlas loading helper that pairs a <see cref="Texture2D"/> with a
/// region map (<see cref="TextureAtlas"/>). Headless — GL upload stays lazy and
/// untested here; these tests pin the CPU-side contract.
/// </summary>
public class AtlasAssetTests
{
    private static string WriteTestPng()
    {
        string path = Path.Combine(Path.GetTempPath(), $"game2d_atlas_{Guid.NewGuid():N}.png");
        using var img = new Image<Rgba32>(4, 2);
        img[0, 0] = new Rgba32(255, 0, 0, 255);   // red, top-left
        img[3, 1] = new Rgba32(0, 0, 255, 255);   // blue, bottom-right
        img.SaveAsPng(path);
        return path;
    }

    [Fact]
    public void FromFile_loads_dimensions_and_applies_region_config()
    {
        string path = WriteTestPng();
        try
        {
            using var asset = TextureAtlasLoader.FromFile(path, atlas =>
            {
                atlas.AddRegion("left", 0, 0, 2, 2);
                atlas.AddRegion("right", 2, 0, 2, 2);
            });

            Assert.Equal(4, asset.Texture.Width);
            Assert.Equal(2, asset.Texture.Height);
            Assert.Equal(2, asset.Regions.RegionCount);
            Assert.True(asset.Regions.TryGetRegion("left", out var left));
            Assert.Equal(new TextureRegion(0, 0, 2, 2), left);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FromFile_texture_pixels_match_the_png()
    {
        string path = WriteTestPng();
        try
        {
            using var asset = TextureAtlasLoader.FromFile(path);

            // 4x2 RGBA; pixel (0,0) red, pixel (3,1) blue, rest transparent.
            Assert.Equal(4 * 2 * 4, asset.Texture.PixelData.Count);
            Assert.Equal(new byte[] { 255, 0, 0, 255 }, asset.Texture.PixelData.Take(4).ToArray());
            var last = asset.Texture.PixelData.Skip(4 * 2 * 4 - 4).Take(4).ToArray();
            Assert.Equal(new byte[] { 0, 0, 255, 255 }, last);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FromStream_loads_without_touching_the_file_system()
    {
        using var img = new Image<Rgba32>(2, 1);
        img[1, 0] = new Rgba32(0, 255, 0, 255);
        using var ms = new MemoryStream();
        img.SaveAsPng(ms);
        ms.Position = 0;

        using var asset = TextureAtlasLoader.FromStream(ms, atlas => atlas.AddRegion("g", 0, 0, 2, 1));

        Assert.Equal(2, asset.Texture.Width);
        Assert.Equal(1, asset.Texture.Height);
        Assert.Equal(1, asset.Regions.RegionCount);
    }

    [Fact]
    public void Configure_may_be_null_producing_an_empty_region_map()
    {
        string path = WriteTestPng();
        try
        {
            using var asset = TextureAtlasLoader.FromFile(path);
            Assert.Equal(0, asset.Regions.RegionCount);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FromFile_rejects_an_empty_path()
    {
        Assert.Throws<ArgumentException>(() => TextureAtlasLoader.FromFile(""));
        Assert.Throws<ArgumentException>(() => TextureAtlasLoader.FromFile("   "));
    }

    [Fact]
    public void Texture_upload_is_lazy_not_triggered_by_loading()
    {
        string path = WriteTestPng();
        try
        {
            using var asset = TextureAtlasLoader.FromFile(path);
            // The GL handle stays 0 until the render layer calls EnsureUploaded;
            // loading must be safe without a GL context.
            Assert.Equal(0u, asset.Texture.Handle);
            Assert.False(asset.Texture.IsUploaded);
        }
        finally
        {
            File.Delete(path);
        }
    }
}