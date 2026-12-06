using Physics2D.Math;
using Xunit;

namespace Game2D.Tests;

/// <summary>
/// SpriteBatch geometry core: turns draw calls into vertices (position, UV,
/// color, depth) and an index buffer. No GL — the M4c backend just uploads
/// these buffers. Positions/sizes are world-space meters when a Camera is
/// given, raw pixels otherwise.
/// </summary>
public class SpriteBatchTests
{
    private static (TextureAtlas atlas, string region) NewAtlas()
    {
        var atlas = new TextureAtlas(64, 32);
        atlas.AddRegion("hero", 16, 8, 16, 16);
        return (atlas, "hero");
    }

    [Fact]
    public void Begin_resets_the_buffer()
    {
        var (atlas, region) = NewAtlas();
        var batch = new SpriteBatch(maxQuads: 4);
        batch.Draw(atlas, region, new Vec2(0, 0));
        Assert.Equal(1, batch.QuadCount);

        batch.Begin();
        Assert.Equal(0, batch.QuadCount);
        Assert.Empty(batch.Vertices);
        Assert.Empty(batch.Indices);
    }

    [Fact]
    public void Draw_emits_four_vertices_and_six_indices()
    {
        var (atlas, region) = NewAtlas();
        var batch = new SpriteBatch();
        batch.Draw(atlas, region, new Vec2(100f, 100f), new Vec2(32f, 32f));

        Assert.Equal(1, batch.QuadCount);
        Assert.Equal(4, batch.Vertices.Count);
        Assert.Equal(6, batch.Indices.Count);
        Assert.Equal(new[] { 0u, 1u, 2u, 2u, 3u, 0u }, batch.Indices);
    }

    [Fact]
    public void Vertex_positions_default_to_the_destination_rectangle()
    {
        var (atlas, region) = NewAtlas();
        var batch = new SpriteBatch();
        batch.Draw(atlas, region, new Vec2(100f, 100f), new Vec2(32f, 32f));

        var v = batch.Vertices;
        Assert.Equal(new Vec2(100f, 100f), new Vec2(v[0].Position.X, v[0].Position.Y)); // top-left
        Assert.Equal(new Vec2(132f, 100f), new Vec2(v[1].Position.X, v[1].Position.Y)); // top-right
        Assert.Equal(new Vec2(132f, 132f), new Vec2(v[2].Position.X, v[2].Position.Y)); // bottom-right
        Assert.Equal(new Vec2(100f, 132f), new Vec2(v[3].Position.X, v[3].Position.Y)); // bottom-left
    }

    [Fact]
    public void Default_size_is_the_region_size_in_pixels()
    {
        var (atlas, region) = NewAtlas();
        var batch = new SpriteBatch();
        batch.Draw(atlas, region, Vec2.Zero); // 16x16 region

        Assert.Equal(16f, batch.Vertices[1].Position.X, 4);
        Assert.Equal(16f, batch.Vertices[2].Position.Y, 4);
    }

    [Fact]
    public void Uvs_come_from_the_atlas_region()
    {
        var (atlas, region) = NewAtlas();
        var batch = new SpriteBatch();
        batch.Draw(atlas, region, Vec2.Zero);

        var v = batch.Vertices;
        Assert.Equal(new Vec2(16f / 64f, 8f / 32f), v[0].Uv);
        Assert.Equal(new Vec2(32f / 64f, 8f / 32f), v[1].Uv);
        Assert.Equal(new Vec2(32f / 64f, 24f / 32f), v[2].Uv);
        Assert.Equal(new Vec2(16f / 64f, 24f / 32f), v[3].Uv);
    }

    [Fact]
    public void Tint_defaults_to_opaque_white_and_can_be_overridden()
    {
        var (atlas, region) = NewAtlas();
        var batch = new SpriteBatch();
        batch.Draw(atlas, region, Vec2.Zero);
        Assert.All(batch.Vertices, v => Assert.Equal(new System.Numerics.Vector4(1, 1, 1, 1), v.Color));

        batch.Begin();
        var red = new System.Numerics.Vector4(1f, 0f, 0f, 0.5f);
        batch.Draw(atlas, region, Vec2.Zero, tint: red);
        Assert.All(batch.Vertices, v => Assert.Equal(red, v.Color));
    }

    [Fact]
    public void Depth_is_written_to_vertex_z()
    {
        var (atlas, region) = NewAtlas();
        var batch = new SpriteBatch();
        batch.Draw(atlas, region, Vec2.Zero, depth: 0.25f);
        Assert.All(batch.Vertices, v => Assert.Equal(0.25f, v.Position.Z, 4));
    }

    [Fact]
    public void Rotation_spins_the_quad_around_its_center()
    {
        var (atlas, region) = NewAtlas();
        var batch = new SpriteBatch();
        // 16x16 at (0,0) -> center (8,8). 90 degrees: top-left corner
        // (-8,-8) local rotates to (8,-8) -> world (16, 0).
        batch.Draw(atlas, region, Vec2.Zero, rotationRadians: System.MathF.PI / 2f);

        var v = batch.Vertices;
        Assert.Equal(16f, v[0].Position.X, 3);
        Assert.Equal(0f, v[0].Position.Y, 3);
        Assert.Equal(16f, v[1].Position.X, 3);
        Assert.Equal(16f, v[1].Position.Y, 3);
        Assert.Equal(0f, v[2].Position.X, 3);
        Assert.Equal(16f, v[2].Position.Y, 3);
        Assert.Equal(0f, v[3].Position.X, 3);
        Assert.Equal(0f, v[3].Position.Y, 3);
    }

    [Fact]
    public void Scale_multiplies_the_destination_size()
    {
        var (atlas, region) = NewAtlas();
        var batch = new SpriteBatch();
        batch.Draw(atlas, region, Vec2.Zero, scale: 2f); // 16x16 region -> 32x32

        Assert.Equal(32f, batch.Vertices[2].Position.X, 4);
        Assert.Equal(32f, batch.Vertices[2].Position.Y, 4);
    }

    [Fact]
    public void Camera_converts_world_meters_to_screen_pixels()
    {
        var (atlas, region) = NewAtlas();
        var cam = new Camera { ViewportWidth = 1280, ViewportHeight = 720 }; // 32 px/m
        var batch = new SpriteBatch();

        // 1m x 1m sprite with top-left at world (1, 0) => screen top-left
        // (640+32, 360) = (672, 360), 32x32 px.
        batch.Draw(atlas, region, new Vec2(1f, 0f), new Vec2(1f, 1f), camera: cam);

        Assert.Equal(672f, batch.Vertices[0].Position.X, 3);
        Assert.Equal(360f, batch.Vertices[0].Position.Y, 3);
        Assert.Equal(704f, batch.Vertices[2].Position.X, 3);
        Assert.Equal(392f, batch.Vertices[2].Position.Y, 3);
    }

    [Fact]
    public void Overflow_beyond_capacity_throws()
    {
        var (atlas, region) = NewAtlas();
        var batch = new SpriteBatch(maxQuads: 2);
        batch.Draw(atlas, region, Vec2.Zero);
        batch.Draw(atlas, region, Vec2.Zero);

        Assert.Throws<InvalidOperationException>(() => batch.Draw(atlas, region, Vec2.Zero));
    }

    [Fact]
    public void Multiple_draws_accumulate_with_index_offsets()
    {
        var (atlas, region) = NewAtlas();
        var batch = new SpriteBatch();
        batch.Draw(atlas, region, Vec2.Zero);
        batch.Draw(atlas, region, new Vec2(100f, 0f));

        Assert.Equal(2, batch.QuadCount);
        Assert.Equal(new uint[] { 0, 1, 2, 2, 3, 0, 4, 5, 6, 6, 7, 4 }, batch.Indices);
        Assert.Equal(100f, batch.Vertices[4].Position.X, 4);
        Assert.Equal(0f, batch.Vertices[4].Position.Y, 4);
    }
}