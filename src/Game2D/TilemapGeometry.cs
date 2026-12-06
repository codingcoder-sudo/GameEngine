using Physics2D;
using Physics2D.Math;

namespace Game2D;

/// <summary>
/// Pure tilemap render math: the tile -> world-rect mapping used to place
/// sprite quads, and the default <see cref="TileType"/> -> atlas region
/// naming. Deterministic float math, no GL — unit-testable headless.
/// </summary>
public static class TilemapGeometry
{
    /// <summary>Default atlas region name for <see cref="TileType.Solid"/> tiles.</summary>
    public const string SolidRegion = "solid";

    /// <summary>Default atlas region name for <see cref="TileType.OneWay"/> tiles.</summary>
    public const string OneWayRegion = "platform";

    /// <summary>
    /// Default sprite map: Solid -> "solid", OneWay -> "platform".
    /// <see cref="TileType.Empty"/> is never mapped (it generates no geometry).
    /// </summary>
    public static IReadOnlyDictionary<TileType, string> DefaultSpriteMap { get; } =
        new Dictionary<TileType, string>
        {
            [TileType.Solid] = SolidRegion,
            [TileType.OneWay] = OneWayRegion,
        };

    /// <summary>
    /// World-space top-left corner of tile (x, y) — the point that projects to
    /// the quad's screen top-left (world is Y-up, screen is Y-down). Matches
    /// <see cref="TileMap"/>'s documented convention that tile (x, y) covers
    /// [origin + (x, y) * TileSize, origin + (x + 1, y + 1) * TileSize]: the
    /// returned corner is (min X, max Y) of that rectangle. Pass it to
    /// <see cref="SpriteBatch.Draw"/>'s position parameter together with the
    /// camera. Tile coordinates are not validated — callers receive in-range
    /// values from <see cref="TilemapCulling.VisibleTiles"/>.
    /// </summary>
    public static Vec2 TileWorldTopLeft(TileMap map, Vec2 origin, int x, int y)
    {
        if (map is null) throw new ArgumentNullException(nameof(map));
        return new Vec2(origin.X + x * map.TileSize, origin.Y + (y + 1) * map.TileSize);
    }
}