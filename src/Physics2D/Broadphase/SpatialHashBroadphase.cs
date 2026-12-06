using System;
using System.Collections.Generic;
using Physics2D.Math;

namespace Physics2D.Broadphase;

/// <summary>
/// Spatial hash grid broadphase. Rebuilt every step: bodies are inserted into
/// all cells their world AABB covers, then each cell proposes body pairs which
/// are deduplicated and AABB-tested. Cell size is ~2x the largest shape extent
/// (clamped), keeping cells small without per-body bookkeeping.
/// </summary>
internal sealed class SpatialHashBroadphase
{
    private readonly Dictionary<long, List<int>> _cells = new();
    private readonly HashSet<long> _seenPairs = new();
    private readonly List<(Body A, Body B)> _pairs = new();

    private Body[] _bodies = Array.Empty<Body>();
    private float _cellSize = 1f;

    /// <summary>Candidate pairs after AABB testing (deduplicated, order unspecified).</summary>
    public IReadOnlyList<(Body A, Body B)> Pairs => _pairs;

    public void Build(IReadOnlyList<Body> bodies)
    {
        _cells.Clear();
        _seenPairs.Clear();
        _pairs.Clear();

        int count = bodies.Count;
        if (count < 2)
        {
            _bodies = Array.Empty<Body>();
            return;
        }

        _bodies = new Body[count];
        for (int i = 0; i < count; i++) _bodies[i] = bodies[i];

        // Cell size ~= the largest shape's diameter (2x its radius), clamped.
        float maxExtent = 0.25f;
        for (int i = 0; i < count; i++)
        {
            Vec2 size = _bodies[i].WorldAabb.Size();
            maxExtent = MathF.Max(maxExtent, MathF.Max(size.X, size.Y));
        }
        _cellSize = MathF.Min(8f, MathF.Max(0.5f, maxExtent));

        for (int i = 0; i < count; i++)
        {
            var aabb = _bodies[i].WorldAabb;
            int x0 = (int)MathF.Floor(aabb.Min.X / _cellSize);
            int x1 = (int)MathF.Floor(aabb.Max.X / _cellSize);
            int y0 = (int)MathF.Floor(aabb.Min.Y / _cellSize);
            int y1 = (int)MathF.Floor(aabb.Max.Y / _cellSize);

            for (int x = x0; x <= x1; x++)
            {
                for (int y = y0; y <= y1; y++)
                {
                    long key = CellKey(x, y);
                    if (!_cells.TryGetValue(key, out var list))
                        _cells[key] = list = new List<int>();
                    list.Add(i);
                }
            }
        }

        foreach (var kvp in _cells)
        {
            var list = kvp.Value;
            for (int i = 0; i < list.Count; i++)
            {
                for (int j = i + 1; j < list.Count; j++)
                {
                    int ia = list[i];
                    int ib = list[j];
                    if (ia == ib) continue;

                    long pairKey = ia < ib
                        ? ((long)ia << 32) | (uint)ib
                        : ((long)ib << 32) | (uint)ia;
                    if (!_seenPairs.Add(pairKey)) continue;

                    if (_bodies[ia].WorldAabb.Overlaps(_bodies[ib].WorldAabb))
                        _pairs.Add((_bodies[ia], _bodies[ib]));
                }
            }
        }
    }

    /// <summary>
    /// Appends every body whose current AABB shares a cell with <paramref name="area"/>
    /// to <paramref name="results"/> (deduplicated, order unspecified). Any body
    /// whose AABB overlaps <paramref name="area"/> is guaranteed to be reported:
    /// the cell containing an overlap point is scanned and the body is inserted
    /// into all cells its AABB covers. Used by the CCD sweep, where the area is
    /// the union of a body's start and end poses. Returns false when the area
    /// covers more than <see cref="MaxQueryCells"/> cells (pathological sweep);
    /// callers then fall back to no candidates.
    /// </summary>
    public bool QueryAabb(Aabb area, List<Body> results)
    {
        int x0 = (int)MathF.Floor(area.Min.X / _cellSize);
        int x1 = (int)MathF.Floor(area.Max.X / _cellSize);
        int y0 = (int)MathF.Floor(area.Min.Y / _cellSize);
        int y1 = (int)MathF.Floor(area.Max.Y / _cellSize);

        long cells = (long)(x1 - x0 + 1) * (y1 - y0 + 1);
        if (cells > MaxQueryCells) return false;

        _querySeen.Clear();
        for (int x = x0; x <= x1; x++)
        {
            for (int y = y0; y <= y1; y++)
            {
                if (!_cells.TryGetValue(CellKey(x, y), out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    if (_querySeen.Add(list[i]))
                        results.Add(_bodies[list[i]]);
                }
            }
        }
        return true;
    }

    private readonly HashSet<int> _querySeen = new();
    private const int MaxQueryCells = 4096;

    private static long CellKey(int x, int y) => ((long)x << 32) ^ (uint)y;
}