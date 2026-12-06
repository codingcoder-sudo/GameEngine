using OpenTK.Graphics.OpenGL;

namespace Game2D.Graphics;

/// <summary>
/// A compiled + linked OpenGL program. Thin RAII wrapper: compiles the vertex
/// and fragment sources, links them, and throws with the driver info log on
/// failure (so GLSL typos surface immediately instead of rendering nothing).
/// <para>
/// Handles are <see cref="int"/> because OpenTK 4.9.4's <c>CreateProgram</c> /
/// <c>CreateShader</c> return <c>int</c>, and the single-argument info-log and
/// source calls only accept <c>int</c> handles.
/// </para>
/// </summary>
public sealed class GlProgram : IDisposable
{
    /// <summary>GL program object name.</summary>
    public int Handle { get; }

    private bool _disposed;

    private GlProgram(int handle) => Handle = handle;

    /// <summary>
    /// Compiles and links a program from GLSL sources. Throws
    /// <see cref="InvalidOperationException"/> with the shader/program info log
    /// when compilation or linking fails.
    /// </summary>
    public static GlProgram CompileLink(string vertexSource, string fragmentSource)
    {
        int program = GL.CreateProgram();

        int vertex = CompileShader(ShaderType.VertexShader, vertexSource);
        int fragment = CompileShader(ShaderType.FragmentShader, fragmentSource);

        GL.AttachShader(program, vertex);
        GL.AttachShader(program, fragment);
        GL.LinkProgram(program);

        // Shaders can be detached/deleted right after linking; the program keeps its copy.
        GL.DetachShader(program, vertex);
        GL.DetachShader(program, fragment);
        GL.DeleteShader(vertex);
        GL.DeleteShader(fragment);

        GL.GetProgram(program, GetProgramParameterName.LinkStatus, out int linkStatus);
        if (linkStatus == 0)
        {
            string log = GL.GetProgramInfoLog(program);
            GL.DeleteProgram(program);
            throw new InvalidOperationException($"Program link failed: {log}");
        }

        return new GlProgram(program);
    }

    private static int CompileShader(ShaderType type, string source)
    {
        int shader = GL.CreateShader(type);
        GL.ShaderSource(shader, source);
        GL.CompileShader(shader);

        GL.GetShader(shader, ShaderParameter.CompileStatus, out int status);
        if (status == 0)
        {
            string log = GL.GetShaderInfoLog(shader);
            GL.DeleteShader(shader);
            throw new InvalidOperationException($"{type} shader compile failed: {log}");
        }

        return shader;
    }

    /// <summary>Makes this program current. Must be called on the GL thread.</summary>
    public void Use()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        GL.UseProgram(Handle);
    }

    /// <summary>Location of a uniform, or -1 when the compiler optimized it out.</summary>
    public int GetUniformLocation(string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return GL.GetUniformLocation(Handle, name);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        GL.DeleteProgram(Handle);
    }
}