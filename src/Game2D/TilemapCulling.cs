using Physics2D;
using Physics2D.Math;

namespace Game2D;

/// <summary>
/// Inclusive tile-index rectangle visible through a camera, clamped to the
/// map. <see cref="IsValid"/> is false when the camera sees no part of the map.
/// </summary>
/// <param name="MinX">Leftmost visible tile column.</param>
/// <param name="MinY">Bottom-most visible tile row.</param>
/// <param name="MaxX">Rightmost visible tile column.</param>
/// <param name="MaxY">Top-most visible tile row.</param>
public readonly record struct TileRange(int MinX, int MinY, int MaxX, int MaxY)
{
    /// <summary>True when the range overlaps the map (i.e. something can be drawn).</summary>
    public bool IsValid => MinX <= MaxX && MinY <= MaxY;
}

/// <summary>One non-empty tile inside the visible range.</summary>
/// <param name="X">Tile column.</param>
/// <param name="Y">Tile row (0 = bottom, Y-up — the <see cref="TileMap"/> convention).</param>
/// <param name="Type">Tile type (never <see cref="TileType.Empty"/>).</param>
public readonly record struct VisibleTile(int X, int Y, TileType Type);

/// <summary>
/// Camera-aware tilemap culling: computes which tiles can appear on screen and
/// enumerates the non-empty ones. Pure math over <see cref="TileMap"/> and
/// <see cref="Camera"/>; the M4c tilemap renderer consumes the result.
/// </summary>
public static class TilemapCulling
{
    /// <summary>
    /// Visible tile range for <paramref name="camera"/>, clamped to
    /// [0, Width-1] x [0, Height-1]. Invalid when the viewport misses the map.
    /// </summary>
    public static TileRange GetVisibleRange(TileMap map, Vec2 origin, Camera camera)
    {
        if (map is null) throw new ArgumentNullException(nameof(map));
        if (camera is null) throw new ArgumentNullException(nameof(camera));

        Vec2 half = camera.VisibleWorldSize * 0.5f;
        Vec2 minWorld = camera.Position - half;
        Vec2 maxWorld = camera.Position + half;

        // Tile indices overlapping the world-space viewport rectangle. Floor on
        // the min edge, floor on the max edge (conservative: a tile touching
        // the viewport edge is included).
        int minX = (int)System.Math.Max(System.MathF.Floor((minWorld.X - origin.X) / map.TileSize), 0f);
        int maxX = (int)System.Math.Min(System.MathF.Floor((maxWorld.X - origin.X) / map.TileSize), map.Width - 1);
        int minY = (int)System.Math.Max(System.MathF.Floor((minWorld.Y - origin.Y) / map.TileSize), 0f);
        int maxY = (int)System.Math.Min(System.MathF.Floor((maxWorld.Y - origin.Y) / map.TileSize), map.Height - 1);

        return new TileRange(minX, minY, maxX, maxY);
    }

    /// <summary>
    /// Enumerate non-empty tiles inside the visible range, row by row
    /// (bottom to top). Empty when the range is invalid.
    /// </summary>
    public static IEnumerable<VisibleTile> VisibleTiles(TileMap map, Vec2 origin, Camera camera)
    {
        var range = GetVisibleRange(map, origin, camera);
        if (!range.IsValid) yield break;

        for (int y = range.MinY; y <= range.MaxY; y++)
        {
            for (int x = range.MinX; x <= range.MaxX; x++)
            {
                TileType type = map.GetTile(x, y);
                if (type != TileType.Empty)
                    yield return new VisibleTile(x, y, type);
            }
        }
    }
}