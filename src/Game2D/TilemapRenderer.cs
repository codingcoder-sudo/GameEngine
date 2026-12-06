using Physics2D;
using Physics2D.Math;

namespace Game2D;

/// <summary>
/// Draws a <see cref="TileMap"/> as sprite quads through a
/// <see cref="SpriteBatch"/>: iterates <see cref="TilemapCulling.VisibleTiles"/>,
/// resolves each tile's atlas region via the sprite map, and emits one
/// camera-space quad per visible non-empty tile. No GL of its own — the batch
/// is uploaded/flushed by the GL backend (M4c5 wiring).
/// <para>
/// Quads are emitted row by row, bottom to top, left to right, sized
/// <see cref="TileMap.TileSize"/> regardless of the sprite's pixel size. Tile
/// types with no sprite-map entry are skipped; a visible tile whose region is
/// missing from the atlas throws (fail-fast, same contract as
/// <see cref="SpriteBatch.Draw"/>). Batch overflow propagates from the batch.
/// </para>
/// </summary>
public sealed class TilemapRenderer
{
    /// <summary>The tile grid being rendered.</summary>
    public TileMap Map { get; }

    /// <summary>World position of tile (0, 0)'s bottom-left corner (meters).</summary>
    public Vec2 Origin { get; }

    /// <summary>Atlas providing the tile sprites.</summary>
    public TextureAtlas Atlas { get; }

    /// <summary>TileType -> atlas region name map (defaults when none was given).</summary>
    public IReadOnlyDictionary<TileType, string> SpriteMap { get; }

    public TilemapRenderer(
        TileMap map,
        Vec2 origin,
        TextureAtlas atlas,
        IReadOnlyDictionary<TileType, string>? spriteMap = null)
    {
        Map = map ?? throw new ArgumentNullException(nameof(map));
        Atlas = atlas ?? throw new ArgumentNullException(nameof(atlas));
        Origin = origin;
        SpriteMap = spriteMap ?? TilemapGeometry.DefaultSpriteMap;
    }

    /// <summary>
    /// Emit one quad per visible non-empty tile into <paramref name="batch"/>.
    /// Call inside the batch's Begin/End window. No-op when the camera sees no
    /// tiles (or none of the visible types are mapped).
    /// </summary>
    public void Draw(SpriteBatch batch, Camera camera, float depth = 0f)
    {
        if (batch is null) throw new ArgumentNullException(nameof(batch));
        if (camera is null) throw new ArgumentNullException(nameof(camera));

        Vec2 tileSize = new(Map.TileSize, Map.TileSize);
        foreach (VisibleTile tile in TilemapCulling.VisibleTiles(Map, Origin, camera))
        {
            if (!SpriteMap.TryGetValue(tile.Type, out string? region))
                continue; // no art for this tile type

            batch.Draw(
                Atlas,
                region,
                TilemapGeometry.TileWorldTopLeft(Map, Origin, tile.X, tile.Y),
                tileSize,
                depth: depth,
                camera: camera);
        }
    }
}