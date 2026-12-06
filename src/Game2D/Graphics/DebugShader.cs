namespace Game2D.Graphics;

/// <summary>
/// GLSL 330 core sources for the debug line renderer: untextured, per-vertex
/// colored lines with a screen-&gt;clip projection uniform. Attribute locations
/// are fixed with <c>layout(location = ...)</c>: 0 = position (vec2, screen
/// pixels Y-down), 1 = color (vec4 RGBA).
/// </summary>
public static class DebugShader
{
    public const string VertexSource = """
#version 330 core

layout(location = 0) in vec2 aPosition;  // screen pixels, Y-down
layout(location = 1) in vec4 aColor;     // RGBA

uniform mat4 uProjection;                // screen -> clip (Y-flip)

out vec4 vColor;

void main()
{
    vColor = aColor;
    gl_Position = uProjection * vec4(aPosition, 0.0, 1.0);
}
""";

    public const string FragmentSource = """
#version 330 core

in vec4 vColor;

out vec4 oColor;

void main()
{
    oColor = vColor;
}
""";
}