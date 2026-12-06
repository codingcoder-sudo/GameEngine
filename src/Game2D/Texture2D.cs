using OpenTK.Graphics.OpenGL;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Game2D;

/// <summary>
/// A 2D texture: CPU-side pixel data plus an optional GL texture handle.
/// Upload is lazy — <see cref="EnsureUploaded"/> creates the GL texture the
/// first time the render layer needs it, so loading is safe headless.
/// <para>
/// Pixel data is always true RGBA byte order (verified against ImageSharp
/// 4.1.4: <c>Rgba32</c> is laid out R,G,B,A in memory), which is what the GL
/// upload uses (<c>PixelFormat.Rgba</c> / <c>PixelInternalFormat.Rgba</c>).
/// Sampling is nearest/nearest with clamp-to-edge for crisp pixel art.
/// </para>
/// </summary>
public sealed class Texture2D : IDisposable
{
    private readonly byte[] _pixels;
    private bool _disposed;

    /// <summary>Texture width in pixels.</summary>
    public int Width { get; }

    /// <summary>Texture height in pixels.</summary>
    public int Height { get; }

    /// <summary>Pixel buffer as RGBA bytes, row-major (4 bytes per pixel).</summary>
    public IReadOnlyList<byte> PixelData => _pixels;

    /// <summary>True once <see cref="Dispose"/> has run.</summary>
    public bool IsDisposed => _disposed;

    /// <summary>GL texture name, or 0 when not yet uploaded. Must only be read/written on the GL thread.</summary>
    public uint Handle { get; private set; }

    /// <summary>True once the GL texture exists (after <see cref="EnsureUploaded"/>).</summary>
    public bool IsUploaded => Handle != 0;

    private Texture2D(int width, int height, byte[] pixels)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        if (pixels.Length != width * height * 4)
            throw new ArgumentException("Pixel buffer must hold width*height*4 RGBA bytes.", nameof(pixels));

        Width = width;
        Height = height;
        _pixels = pixels;
    }

    /// <summary>Captures an already-loaded <see cref="Rgba32"/> image (pixels are copied).</summary>
    public static Texture2D FromImage(Image<Rgba32> image)
    {
        if (image is null) throw new ArgumentNullException(nameof(image));

        var pixels = new byte[image.Width * image.Height * 4];
        image.CopyPixelDataTo(pixels);
        return new Texture2D(image.Width, image.Height, pixels);
    }

    /// <summary>Loads a texture from a file (any format ImageSharp supports; converted to RGBA).</summary>
    public static Texture2D FromFile(string path)
    {
        if (string.IsNullOrEmpty(path)) throw new ArgumentException("Path must not be empty.", nameof(path));
        using var stream = File.OpenRead(path);
        return FromStream(stream);
    }

    /// <summary>Loads a texture from a stream (consumed and disposed by the caller's stream lifetime).</summary>
    public static Texture2D FromStream(Stream stream)
    {
        if (stream is null) throw new ArgumentNullException(nameof(stream));
        using Image<Rgba32> image = Image.Load<Rgba32>(stream);
        return FromImage(image);
    }

    /// <summary>Creates an empty opaque-white texture (the default fill when nothing is bound).</summary>
    public static Texture2D CreateEmpty(int width, int height)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

        var pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i + 0] = 255; // R
            pixels[i + 1] = 255; // G
            pixels[i + 2] = 255; // B
            pixels[i + 3] = 255; // A
        }
        return new Texture2D(width, height, pixels);
    }

    /// <summary>
    /// Creates the GL texture and uploads the pixel buffer if not already
    /// uploaded. Must be called on the GL thread (a current context is
    /// required). Idempotent: subsequent calls are no-ops. Nearest/nearest
    /// sampling + clamp-to-edge wrap for pixel-art crispness.
    /// </summary>
    public void EnsureUploaded()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsUploaded) return;

        GL.GenTextures(1, out uint handle);
        GL.BindTexture(TextureTarget.Texture2D, handle);
        GL.TexImage2D(
            TextureTarget.Texture2D,
            level: 0,
            PixelInternalFormat.Rgba,
            Width,
            Height,
            border: 0,
            PixelFormat.Rgba,
            PixelType.UnsignedByte,
            _pixels);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        Handle = handle;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    private void Dispose(bool disposing)
    {
        if (_disposed) return;
        _disposed = true;
        // Delete the GL texture if it was ever uploaded. Safe to call when no
        // context exists yet (handle stays 0) — GL.DeleteTexture is a no-op then.
        if (IsUploaded)
        {
            GL.DeleteTexture(Handle);
            Handle = 0;
        }
    }
}