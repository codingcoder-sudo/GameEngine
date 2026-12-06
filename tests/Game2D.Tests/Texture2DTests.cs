using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace Game2D.Tests;

/// <summary>
/// Texture2D's CPU side: loading an ImageSharp image and exposing its pixels as
/// an RGBA byte buffer. The GL upload is a separate (non-headless) concern; these
/// tests pin the pixel contract the GL backend relies on — true RGBA byte order.
/// </summary>
public class Texture2DTests
{
    private static Image<Rgba32> MakeTestImage()
    {
        var img = new Image<Rgba32>(2, 2);
        img[0, 0] = new Rgba32(255, 0, 0, 255);   // red
        img[1, 0] = new Rgba32(0, 255, 0, 255);   // green
        img[0, 1] = new Rgba32(0, 0, 255, 255);   // blue
        img[1, 1] = new Rgba32(0, 0, 0, 0);       // transparent black
        return img;
    }

    [Fact]
    public void FromImage_captures_dimensions()
    {
        using var img = MakeTestImage();
        using var tex = Texture2D.FromImage(img);

        Assert.Equal(2, tex.Width);
        Assert.Equal(2, tex.Height);
    }

    [Fact]
    public void FromImage_exposes_pixels_as_rgba_in_row_major_order()
    {
        using var img = MakeTestImage();
        using var tex = Texture2D.FromImage(img);

        Assert.Equal(2 * 2 * 4, tex.PixelData.Count);

        // Row y=0: pixel (0,0) then (1,0).
        var row0 = tex.PixelData.Take(8).ToArray();
        Assert.Equal(new byte[] { 255, 0, 0, 255, 0, 255, 0, 255 }, row0);

        // Row y=1: pixel (0,1) then (1,1).
        var row1 = tex.PixelData.Skip(8).Take(8).ToArray();
        Assert.Equal(new byte[] { 0, 0, 255, 255, 0, 0, 0, 0 }, row1);
    }

    [Fact]
    public void FromImage_copies_so_later_image_edits_do_not_leak()
    {
        using var img = MakeTestImage();
        using var tex = Texture2D.FromImage(img);

        img[0, 0] = new Rgba32(9, 9, 9, 9); // mutate the source after capture

        Assert.Equal(255, tex.PixelData[0]); // texture still sees the original red
    }

    [Fact]
    public void FromStream_decodes_a_png_round_trip()
    {
        using var img = MakeTestImage();
        using var ms = new MemoryStream();
        img.SaveAsPng(ms);
        ms.Position = 0;

        using var tex = Texture2D.FromStream(ms);

        Assert.Equal(2, tex.Width);
        Assert.Equal(2, tex.Height);
        // Pixel (0,0) survived the PNG encode/decode exactly.
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, tex.PixelData.Take(4).ToArray());
    }

    [Fact]
    public void Constructor_rejects_zero_dimensions()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Texture2D.CreateEmpty(0, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => Texture2D.CreateEmpty(4, 0));
    }

    [Fact]
    public void CreateEmpty_produces_a_transparent_white_texture()
    {
        using var tex = Texture2D.CreateEmpty(2, 2);
        Assert.Equal(2, tex.Width);
        Assert.Equal(2, tex.Height);
        // 2x2 of opaque white (the default "no texture" fill).
        Assert.Equal(16, tex.PixelData.Count);
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(255, tex.PixelData[i * 4 + 0]);
            Assert.Equal(255, tex.PixelData[i * 4 + 1]);
            Assert.Equal(255, tex.PixelData[i * 4 + 2]);
            Assert.Equal(255, tex.PixelData[i * 4 + 3]);
        }
    }
}