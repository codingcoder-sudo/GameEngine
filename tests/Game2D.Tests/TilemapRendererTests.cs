using Physics2D;
using Physics2D.Math;
using Xunit;

namespace Game2D.Tests;

/// <summary>
/// M4c4: tilemap renderer — the tile -> world rect mapping and quad emission
/// through <see cref="SpriteBatch"/>. Headless (no GL): the renderer only fills
/// batch geometry, which the M4c2 backend uploads.
/// </summary>
public class TilemapRendererTests
{
    private static TextureAtlas TileAtlas()
    {
        var atlas = new TextureAtlas(32, 32);
        atlas.AddRegion("solid", 0, 0, 8, 8);
        atlas.AddRegion("platform", 8, 0, 8, 8);
        return atlas;
    }

    /// <summary>960x540 @ 32 px/m centered on (1, 1): covers a 2x2 m map at the origin.</summary>
    private static Camera CoveringCamera() => new()
    {
        Position = new Vec2(1f, 1f),
        ViewportWidth = 960,
        ViewportHeight = 540,
        PixelsPerMeter = 32f,
    };

    [Fact]
    public void TileWorldTopLeft_matches_the_map_convention()
    {
        var map = new TileMap(4, 3, 1f);

        // Tile (2, 1) covers [origin + (2,1), origin + (3,2)]; its top-left
        // corner (min X, max Y — the screen top-left in a Y-up world) is:
        Vec2 corner = TilemapGeometry.TileWorldTopLeft(map, new Vec2(5f, 7f), 2, 1);
        Assert.Equal(7f, corner.X, 4);
        Assert.Equal(9f, corner.Y, 4);

        // Fractional tile size.
        var small = new TileMap(8, 8, 0.5f);
        Vec2 c2 = TilemapGeometry.TileWorldTopLeft(small, new Vec2(0f, 0f), 3, 2);
        Assert.Equal(1.5f, c2.X, 4);
        Assert.Equal(1.5f, c2.Y, 4);

        // Negative origin.
        Vec2 c3 = TilemapGeometry.TileWorldTopLeft(map, new Vec2(-2f, -3f), 0, 0);
        Assert.Equal(-2f, c3.X, 4);
        Assert.Equal(-2f, c3.Y, 4);
    }

    [Fact]
    public void TileWorldTopLeft_rejects_null_map()
    {
        Assert.Throws<ArgumentNullException>(
            () => TilemapGeometry.TileWorldTopLeft(null!, new Vec2(), 0, 0));
    }

    [Fact]
    public void Default_sprite_map_covers_solid_and_one_way()
    {
        Assert.Equal("solid", TilemapGeometry.DefaultSpriteMap[TileType.Solid]);
        Assert.Equal("platform", TilemapGeometry.DefaultSpriteMap[TileType.OneWay]);
        Assert.False(TilemapGeometry.DefaultSpriteMap.ContainsKey(TileType.Empty));
        Assert.Equal(2, TilemapGeometry.DefaultSpriteMap.Count);
    }

    [Fact]
    public void Draw_emits_one_quad_per_visible_tile()
    {
        var map = new TileMap(2, 2, 1f);
        map.FillRect(0, 0, 2, 2, TileType.Solid);
        var renderer = new TilemapRenderer(map, new Vec2(0f, 0f), TileAtlas());
        var batch = new SpriteBatch();

        renderer.Draw(batch, CoveringCamera());

        Assert.Equal(4, batch.QuadCount);
        Assert.Equal(16, batch.Vertices.Count);
        Assert.Equal(24, batch.Indices.Count);
    }

    [Fact]
    public void Quads_are_emitted_row_major_bottom_to_top()
    {
        var map = new TileMap(2, 2, 1f);
        map.FillRect(0, 0, 2, 2, TileType.Solid);
        var renderer = new TilemapRenderer(map, new Vec2(0f, 0f), TileAtlas());
        var batch = new SpriteBatch();

        renderer.Draw(batch, CoveringCamera());

        // Camera (1,1) @ 32 px/m, 960x540: world (0,1) -> screen (448, 270).
        // Order: quad 0 = tile (0,0), quad 1 = (1,0), quad 2 = (0,1), quad 3 = (1,1).
        Assert.Equal(448f, batch.Vertices[0].Position.X, 3);
        Assert.Equal(270f, batch.Vertices[0].Position.Y, 3);
        Assert.Equal(480f, batch.Vertices[4].Position.X, 3);
        Assert.Equal(270f, batch.Vertices[4].Position.Y, 3);
        Assert.Equal(448f, batch.Vertices[8].Position.X, 3);
        Assert.Equal(238f, batch.Vertices[8].Position.Y, 3);
        Assert.Equal(480f, batch.Vertices[12].Position.X, 3);
        Assert.Equal(238f, batch.Vertices[12].Position.Y, 3);
    }

    [Fact]
    public void Quad_size_is_tile_size_not_region_pixel_size()
    {
        var map = new TileMap(2, 2, 1f);
        map.SetTile(0, 0, TileType.Solid);
        var renderer = new TilemapRenderer(map, new Vec2(0f, 0f), TileAtlas()); // 8x8 px region
        var batch = new SpriteBatch();

        renderer.Draw(batch, CoveringCamera());

        // TileSize 1 m at 32 px/m -> a 32x32 px quad despite the 8x8 px region.
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            minX = System.Math.Min(minX, batch.Vertices[i].Position.X);
            maxX = System.Math.Max(maxX, batch.Vertices[i].Position.X);
            minY = System.Math.Min(minY, batch.Vertices[i].Position.Y);
            maxY = System.Math.Max(maxY, batch.Vertices[i].Position.Y);
        }
        Assert.Equal(32f, maxX - minX, 3);
        Assert.Equal(32f, maxY - minY, 3);
    }

    [Fact]
    public void Empty_tiles_are_skipped()
    {
        var map = new TileMap(2, 2, 1f);
        map.SetTile(0, 0, TileType.Solid);
        map.SetTile(1, 1, TileType.OneWay);
        var renderer = new TilemapRenderer(map, new Vec2(0f, 0f), TileAtlas());
        var batch = new SpriteBatch();

        renderer.Draw(batch, CoveringCamera());

        Assert.Equal(2, batch.QuadCount);
    }

    [Fact]
    public void Tile_types_without_a_sprite_mapping_are_skipped()
    {
        var map = new TileMap(2, 1, 1f);
        map.SetTile(0, 0, TileType.Solid);
        map.SetTile(1, 0, TileType.OneWay);
        var solidOnly = new Dictionary<TileType, string> { [TileType.Solid] = "solid" };
        var renderer = new TilemapRenderer(map, new Vec2(0f, 0f), TileAtlas(), solidOnly);
        var batch = new SpriteBatch();

        renderer.Draw(batch, CoveringCamera());

        Assert.Equal(1, batch.QuadCount);
    }

    [Fact]
    public void Camera_culling_limits_drawn_tiles()
    {
        var map = new TileMap(50, 50, 1f);
        map.FillRect(0, 0, 50, 50, TileType.Solid);
        var renderer = new TilemapRenderer(map, new Vec2(0f, 0f), TileAtlas());
        var batch = new SpriteBatch();
        var camera = new Camera
        {
            Position = new Vec2(0.5f, 0.5f),
            ViewportWidth = 64,
            ViewportHeight = 64,
            PixelsPerMeter = 32f,
        };

        renderer.Draw(batch, camera);

        // Visible world = 2x2 m at the map's origin corner -> tiles (0..1, 0..1).
        Assert.Equal(4, batch.QuadCount);
    }

    [Fact]
    public void Camera_facing_away_from_the_map_draws_nothing()
    {
        var map = new TileMap(4, 4, 1f);
        map.FillRect(0, 0, 4, 4, TileType.Solid);
        var renderer = new TilemapRenderer(map, new Vec2(0f, 0f), TileAtlas());
        var batch = new SpriteBatch();
        var camera = new Camera
        {
            Position = new Vec2(1000f, 1000f),
            ViewportWidth = 64,
            ViewportHeight = 64,
            PixelsPerMeter = 32f,
        };

        renderer.Draw(batch, camera);

        Assert.Equal(0, batch.QuadCount);
        Assert.Empty(batch.Vertices);
    }

    [Fact]
    public void Missing_atlas_region_throws()
    {
        var map = new TileMap(1, 1, 1f);
        map.SetTile(0, 0, TileType.Solid);
        var atlas = new TextureAtlas(8, 8); // no regions at all
        var renderer = new TilemapRenderer(map, new Vec2(0f, 0f), atlas);
        var batch = new SpriteBatch();

        // Fail-fast, same contract as SpriteBatch.Draw.
        Assert.Throws<KeyNotFoundException>(() => renderer.Draw(batch, CoveringCamera()));
    }

    [Fact]
    public void Draw_throws_on_batch_overflow()
    {
        var map = new TileMap(2, 2, 1f);
        map.FillRect(0, 0, 2, 2, TileType.Solid);
        var renderer = new TilemapRenderer(map, new Vec2(0f, 0f), TileAtlas());
        var batch = new SpriteBatch(maxQuads: 2);

        Assert.Throws<InvalidOperationException>(() => renderer.Draw(batch, CoveringCamera()));
    }

    [Fact]
    public void Constructor_and_Draw_reject_nulls()
    {
        var map = new TileMap(1, 1, 1f);
        var atlas = TileAtlas();
        var batch = new SpriteBatch();

        Assert.Throws<ArgumentNullException>(() => new TilemapRenderer(null!, new Vec2(), atlas));
        Assert.Throws<ArgumentNullException>(() => new TilemapRenderer(map, new Vec2(), null!));
        Assert.Throws<ArgumentNullException>(
            () => new TilemapRenderer(map, new Vec2(), atlas, null).Draw(null!, CoveringCamera()));
        Assert.Throws<ArgumentNullException>(
            () => new TilemapRenderer(map, new Vec2(), atlas).Draw(batch, null!));
    }
}