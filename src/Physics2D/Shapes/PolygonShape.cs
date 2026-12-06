using System;
using System.Collections.Generic;
using Physics2D.Math;

namespace Physics2D.Shapes;

/// <summary>
/// Convex polygon. Vertices are stored counter-clockwise and relative to the
/// polygon centroid, so the shape origin sits at the center of mass.
/// </summary>
public class PolygonShape : Shape
{
    private const float PositionEpsilon = 1e-6f;
    private const float AreaEpsilon = 1e-8f;

    private readonly List<Vec2> _vertices = new();
    private float _area;

    public IReadOnlyList<Vec2> Vertices => _vertices;

    public override float Area => _area;

    public PolygonShape(Vec2[] vertices)
    {
        if (vertices is null) throw new ArgumentNullException(nameof(vertices));

        // 1. Remove consecutive duplicates (including the wrap-around pair).
        var cleaned = new List<Vec2>(vertices.Length);
        foreach (var v in vertices)
        {
            if (cleaned.Count == 0 || Vec2.Distance(v, cleaned[^1]) > PositionEpsilon)
                cleaned.Add(v);
        }
        while (cleaned.Count > 1 && Vec2.Distance(cleaned[0], cleaned[^1]) <= PositionEpsilon)
            cleaned.RemoveAt(cleaned.Count - 1);

        if (cleaned.Count < 3)
            throw new ArgumentException("A polygon needs at least 3 distinct vertices.", nameof(vertices));

        // 2. Signed area; enforce counter-clockwise winding.
        float signedArea = 0;
        for (int i = 0; i < cleaned.Count; i++)
        {
            Vec2 a = cleaned[i], b = cleaned[(i + 1) % cleaned.Count];
            signedArea += Vec2.Cross(a, b);
        }
        signedArea *= 0.5f;
        if (MathF.Abs(signedArea) < AreaEpsilon)
            throw new ArgumentException("Polygon has zero area (vertices are collinear).", nameof(vertices));
        if (signedArea < 0)
            cleaned.Reverse();

        // 3. Drop collinear vertices.
        var filtered = new List<Vec2>(cleaned.Count);
        for (int i = 0; i < cleaned.Count; i++)
        {
            Vec2 prev = cleaned[(i - 1 + cleaned.Count) % cleaned.Count];
            Vec2 cur = cleaned[i];
            Vec2 next = cleaned[(i + 1) % cleaned.Count];
            if (MathF.Abs(Vec2.Cross(cur - prev, next - cur)) > PositionEpsilon)
                filtered.Add(cur);
        }
        if (filtered.Count < 3)
            throw new ArgumentException("Polygon degenerates after removing collinear vertices.", nameof(vertices));

        // 4. Centroid (area-weighted), then translate vertices to be centroid-relative.
        Vec2 centroid = Vec2.Zero;
        float twiceArea = 0;
        for (int i = 0; i < filtered.Count; i++)
        {
            Vec2 a = filtered[i], b = filtered[(i + 1) % filtered.Count];
            float cross = Vec2.Cross(a, b);
            twiceArea += cross;
            centroid += (a + b) * cross;
        }
        centroid *= 1f / (3f * twiceArea);

        foreach (var v in filtered)
            _vertices.Add(v - centroid);
        _area = twiceArea * 0.5f;

        // 5. Validate convexity (CCW => all edge turns left).
        for (int i = 0; i < _vertices.Count; i++)
        {
            Vec2 a = _vertices[i];
            Vec2 b = _vertices[(i + 1) % _vertices.Count];
            Vec2 c = _vertices[(i + 2) % _vertices.Count];
            if (Vec2.Cross(b - a, c - b) < -PositionEpsilon)
                throw new ArgumentException("Polygon must be convex.", nameof(vertices));
        }
    }

    public override MassData ComputeMass(float density)
    {
        // Inertia about the centroid: I = (density / 12) * sum over edges of
        // cross(p1, p2) * (|p1|^2 + p1.p2 + |p2|^2), vertices centroid-relative.
        float inertia = 0;
        for (int i = 0; i < _vertices.Count; i++)
        {
            Vec2 p1 = _vertices[i];
            Vec2 p2 = _vertices[(i + 1) % _vertices.Count];
            float cross = Vec2.Cross(p1, p2);
            float sum = Vec2.Dot(p1, p1) + Vec2.Dot(p1, p2) + Vec2.Dot(p2, p2);
            inertia += cross * sum;
        }
        inertia *= density / 12f;

        return new MassData
        {
            Mass = density * _area,
            Inertia = inertia,
            Center = Vec2.Zero,
        };
    }

    public override Aabb ComputeAabb(Transform transform)
    {
        Vec2 min = transform.ToWorld(_vertices[0]);
        Vec2 max = min;
        for (int i = 1; i < _vertices.Count; i++)
        {
            Vec2 w = transform.ToWorld(_vertices[i]);
            min = Vec2.Min(min, w);
            max = Vec2.Max(max, w);
        }
        return new Aabb(min, max);
    }

    public override Vec2 GetSupport(Vec2 direction)
    {
        Vec2 best = _vertices[0];
        float bestDot = Vec2.Dot(best, direction);
        for (int i = 1; i < _vertices.Count; i++)
        {
            float d = Vec2.Dot(_vertices[i], direction);
            if (d > bestDot)
            {
                bestDot = d;
                best = _vertices[i];
            }
        }
        return best;
    }

    public override bool ContainsPoint(Vec2 localPoint)
    {
        // Convex CCW polygon: inside iff on the inner side of every edge.
        // For edge (a -> b) with d = b - a, the outward normal is (d.Y, -d.X).
        for (int i = 0; i < _vertices.Count; i++)
        {
            Vec2 a = _vertices[i];
            Vec2 b = _vertices[(i + 1) % _vertices.Count];
            Vec2 d = b - a;
            Vec2 outward = new Vec2(d.Y, -d.X).Normalized();
            if (Vec2.Dot(outward, localPoint - a) > PositionEpsilon)
                return false;
        }
        return true;
    }

    public override bool RayCast(Vec2 origin, Vec2 direction, in Transform transform,
        out float fraction, out Vec2 normal)
    {
        fraction = 0f;
        normal = Vec2.Zero;

        float dirLength = direction.Length();
        if (dirLength <= 0f) return false;

        // Work in local space. The transform rotation preserves distances, so
        // hit distances (and therefore fractions) are unchanged.
        Vec2 localOrigin = transform.ToLocal(origin);
        Vec2 localDir = transform.R.Transpose().Mul(direction) * (1f / dirLength); // unit

        // Half-space clipping: the polygon is the intersection of the half-spaces
        // behind each edge's outward plane. The entry face is the one crossed last
        // among the faces the ray starts outside of and moves into.
        float tEnter = 0f;
        Vec2 enterNormal = Vec2.Zero;
        bool foundEnter = false;
        float tLeave = dirLength;

        int count = _vertices.Count;
        for (int i = 0; i < count; i++)
        {
            Vec2 v1 = _vertices[i];
            Vec2 v2 = _vertices[(i + 1) % count];
            Vec2 edge = v2 - v1;
            // Outward normal of a CCW edge: rotate the edge direction -90 degrees.
            Vec2 faceNormal = new Vec2(edge.Y, -edge.X).Normalized();

            float s0 = Vec2.Dot(faceNormal, localOrigin - v1); // > 0: origin outside plane
            float den = Vec2.Dot(faceNormal, localDir);

            if (MathF.Abs(den) < 1e-6f)
            {
                if (s0 > 0f) return false; // parallel and outside: never enters
                continue;
            }

            if (den < 0f)
            {
                // Crossing inward (outside -> inside plane).
                if (s0 > 0f)
                {
                    float t = -s0 / den; // > 0 since s0 > 0, den < 0
                    if (t > tEnter)
                    {
                        tEnter = t;
                        enterNormal = faceNormal;
                        foundEnter = true;
                    }
                }
                // s0 <= 0: already inside this half-space, no constraint.
            }
            else
            {
                // Crossing outward (inside -> outside plane).
                if (s0 > 0f) return false; // outside and moving further out: miss
                float t = -s0 / den;
                if (t < tLeave) tLeave = t;
            }
        }

        if (!foundEnter || tEnter > tLeave) return false;

        fraction = tEnter / dirLength;
        normal = transform.R.Mul(enterNormal);
        return true;
    }
}