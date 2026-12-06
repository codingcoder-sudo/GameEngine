namespace Game2D.Graphics;

/// <summary>
/// GLSL 330 core sources for the sprite batch: textured, tinted quads with a
/// screen-&gt;clip projection uniform. Attribute locations are fixed with
/// <c>layout(location = ...)</c> to match the packed vertex layout in
/// <see cref="RenderMath"/> (x, y, z, u, v, r, g, b, a — 9 floats, 36-byte
/// stride), so no <c>BindAttribLocation</c> is needed.
/// <para>
/// Colors are straight (non-premultiplied) alpha: the fragment output is
/// <c>texture * tint</c>, meant for <c>SrcAlpha / OneMinusSrcAlpha</c> blending.
/// </para>
/// </summary>
public static class SpriteShader
{
    public const string VertexSource = """
#version 330 core

layout(location = 0) in vec2 aPosition;  // screen pixels, Y-down
layout(location = 1) in float aDepth;    // draw-order hint (passed through)
layout(location = 2) in vec2 aTexCoord;  // atlas UV
layout(location = 3) in vec4 aColor;     // tint

uniform mat4 uProjection;                // screen -> clip (Y-flip)

out vec2 vTexCoord;
out vec4 vColor;

void main()
{
    vTexCoord = aTexCoord;
    vColor = aColor;
    gl_Position = uProjection * vec4(aPosition, aDepth, 1.0);
}
""";

    public const string FragmentSource = """
#version 330 core

in vec2 vTexCoord;
in vec4 vColor;

uniform sampler2D uTexture;

out vec4 oColor;

void main()
{
    oColor = texture(uTexture, vTexCoord) * vColor;
}
""";
}