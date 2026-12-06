using System;
using System.Collections.Generic;
using Physics2D.Math;
using Physics2D.Shapes;

namespace Physics2D;

/// <summary>
/// Tile classification used by <see cref="TileMap"/>.
/// </summary>
public enum TileType
{
    /// <summary>No tile: generates no geometry.</summary>
    Empty,

    /// <summary>Solid tile: blocks from every direction.</summary>
    Solid,

    /// <summary>
    /// One-way platform: blocks bodies falling onto it from above; bodies
    /// rising through it or entering from the side pass through.
    /// </summary>
    OneWay,
}

/// <summary>
/// An in-memory tile grid with a runtime construction API (no file I/O in v1).
/// Row 0 is the bottom row (Y-up); tile (x, y) covers the world rectangle
/// [origin + (x, y) * TileSize, origin + (x + 1, y + 1) * TileSize].
/// <see cref="BuildBodies"/> merges horizontal runs of equal type into static
/// box bodies; grid edits only take effect on the next build.
/// </summary>
public class TileMap
{
    private readonly TileType[,] _tiles;
    private readonly List<Body> _builtBodies = new();
    private World? _world;

    public int Width { get; }
    public int Height { get; }

    /// <summary>Tile edge length in meters.</summary>
    public float TileSize { get; }

    public TileMap(int width, int height, float tileSize)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width), "Width must be positive.");
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height), "Height must be positive.");
        if (tileSize <= 0f) throw new ArgumentOutOfRangeException(nameof(tileSize), "TileSize must be positive.");

        Width = width;
        Height = height;
        TileSize = tileSize;
        _tiles = new TileType[width, height];
    }

    public TileType GetTile(int x, int y)
    {
        ValidateCoords(x, y);
        return _tiles[x, y];
    }

    public void SetTile(int x, int y, TileType type)
    {
        ValidateCoords(x, y);
        _tiles[x, y] = type;
    }

    /// <summary>
    /// Fills the inclusive rectangle [x, x + width - 1] x [y, y + height - 1].
    /// Throws if any cell of the rectangle lies outside the map.
    /// </summary>
    public void FillRect(int x, int y, int width, int height, TileType type)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width), "Width must be positive.");
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height), "Height must be positive.");
        if (x < 0 || y < 0 || width > Width - x || height > Height - y)
            throw new ArgumentOutOfRangeException(nameof(x), "FillRect extends outside the map.");

        for (int ty = y; ty < y + height; ty++)
            for (int tx = x; tx < x + width; tx++)
                _tiles[tx, ty] = type;
    }

    /// <summary>
    /// Builds static bodies for all non-empty tiles and adds them to
    /// <paramref name="world"/>. Horizontal runs of equal type are merged into
    /// one body each (a single centered box fixture spanning the run). Any
    /// bodies created by a previous call are destroyed first, so the grid can
    /// be edited and rebuilt in place; the returned list owns the new bodies.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public List<Body> BuildBodies(World world, Vec2 origin)
    {
        if (world is null) throw new ArgumentNullException(nameof(world));

        ClearBodies();
        _world = world;

        var created = new List<Body>();
        for (int row = 0; row < Height; row++)
        {
            int x = 0;
            while (x < Width)
            {
                TileType type = _tiles[x, row];
                if (type == TileType.Empty)
                {
                    x++;
                    continue;
                }

                int end = x + 1;
                while (end < Width && _tiles[end, row] == type) end++;

                int runLength = end - x;
                var center = new Vec2(
                    origin.X + (x + runLength * 0.5f) * TileSize,
                    origin.Y + (row + 0.5f) * TileSize);
                var halfExtents = new Vec2(runLength * TileSize * 0.5f, TileSize * 0.5f);

                var body = world.CreateBody(BodyType.Static);
                body.SetTransform(center, 0f);
                body.CreateFixture(BoxShape.Create(halfExtents),
                    new FixtureDef { IsOneWay = type == TileType.OneWay });

                _builtBodies.Add(body);
                created.Add(body);
                x = end;
            }
        }

        return created;
    }

    /// <summary>
    /// Destroys the bodies created by <see cref="BuildBodies"/>. Bodies the
    /// caller already destroyed are skipped; the grid itself is untouched.
    /// </summary>
    public void ClearBodies()
    {
        if (_world != null)
        {
            foreach (var body in _builtBodies)
                _world.DestroyBody(body); // no-op if the body was already removed
        }
        _builtBodies.Clear();
    }

    private void ValidateCoords(int x, int y)
    {
        if ((uint)x >= (uint)Width)
            throw new ArgumentOutOfRangeException(nameof(x), $"X must be in [0, {Width - 1}].");
        if ((uint)y >= (uint)Height)
            throw new ArgumentOutOfRangeException(nameof(y), $"Y must be in [0, {Height - 1}].");
    }
}