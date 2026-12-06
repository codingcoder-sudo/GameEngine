using System;
using Physics2D.Math;
using Physics2D.Shapes;

namespace Physics2D;

/// <summary>
/// Result of a narrowphase collision query between two shapes.
/// The normal always points from the first shape (A) to the second (B).
/// </summary>
public struct Manifold
{
    /// <summary>World-space collision normal, A -> B (unit length).</summary>
    public Vec2 Normal;

    /// <summary>Number of contact points: 0, 1 or 2.</summary>
    public int PointCount;

    /// <summary>World-space contact point(s).</summary>
    public Vec2 Point0;
    public Vec2 Point1;

    /// <summary>Penetration depth(s) along the normal (>= 0 when overlapping).</summary>
    public float Penetration0;
    public float Penetration1;

    /// <summary>
    /// Per-point feature ids used to match contact points across steps for
    /// warm starting. Encoding:
    /// - circle/circle: 0
    /// - circle/polygon: closest polygon edge index
    /// - polygon/polygon: (referenceEdge &lt;&lt; 16) | (incidentEdge &lt;&lt; 2) | tag,
    ///   where tag 0/1 = incident edge endpoints, 2/3 = clip intersections.
    /// </summary>
    public uint FeatureId0;
    public uint FeatureId1;
}

/// <summary>
/// Narrowphase collision detection: circle-circle, circle-polygon and
/// polygon-polygon (SAT with reference/incident face clipping).
/// </summary>
public static class Collision
{
    private const float Epsilon = 1e-6f;

    /// <summary>Tolerance for preferring polygon A as the reference face.</summary>
    private const float ClipTolerance = 0.001f;

    /// <summary>
    /// Collision test between two fixtures on two bodies. The manifold normal
    /// points from fixture A's body to fixture B's body.
    /// </summary>
    public static bool Collide(Fixture a, Body bodyA, Fixture b, Body bodyB, out Manifold manifold)
    {
        manifold = default;
        return Collide(a, bodyA.GetTransform(), b, bodyB.GetTransform(), out manifold);
    }

    /// <summary>
    /// Collision test between two fixtures at explicit transforms. Used by the
    /// CCD sweep to evaluate hypothetical poses without mutating body state;
    /// semantics are identical to the <see cref="Body"/>-based overload.
    /// </summary>
    public static bool Collide(Fixture a, Transform ta, Fixture b, Transform tb, out Manifold manifold)
    {
        manifold = default;

        if (a.Shape is CircleShape ca && b.Shape is CircleShape cb)
            return CollideCircles(ca, ta, cb, tb, out manifold);

        if (a.Shape is CircleShape cirA && b.Shape is PolygonShape polyB)
        {
            // CollideCirclePolygon returns the polygon -> circle normal; flip to A -> B.
            bool hit = CollideCirclePolygon(cirA, ta, polyB, tb, out manifold);
            if (hit) Flip(ref manifold);
            return hit;
        }

        if (a.Shape is PolygonShape polyA && b.Shape is CircleShape cirB)
            // polygon -> circle is already A -> B here.
            return CollideCirclePolygon(cirB, tb, polyA, ta, out manifold);

        if (a.Shape is PolygonShape pa && b.Shape is PolygonShape pb)
            return CollidePolygons(pa, ta, pb, tb, out manifold);

        return false;
    }

    /// <summary>Circle vs circle. Normal points from A to B.</summary>
    public static bool CollideCircles(CircleShape a, Transform ta, CircleShape b, Transform tb, out Manifold manifold)
    {
        manifold = default;
        Vec2 centerA = ta.Position; // circle shapes are centered at the shape origin
        Vec2 centerB = tb.Position;
        Vec2 d = centerB - centerA;
        float radii = a.Radius + b.Radius;
        float distSq = d.LengthSquared();
        if (distSq > radii * radii) return false;

        float dist = MathF.Sqrt(distSq);
        Vec2 normal = dist > Epsilon ? d * (1f / dist) : new Vec2(1, 0);

        manifold.Normal = normal;
        manifold.PointCount = 1;
        manifold.Point0 = centerA + normal * a.Radius;
        manifold.Penetration0 = radii - dist;
        manifold.FeatureId0 = 0;
        return true;
    }

    /// <summary>
    /// Circle vs convex polygon. The manifold normal points from the polygon
    /// to the circle.
    /// </summary>
    public static bool CollideCirclePolygon(CircleShape circle, Transform tc, PolygonShape polygon, Transform tp, out Manifold manifold)
    {
        manifold = default;
        var verts = polygon.Vertices;
        int count = verts.Count;
        Vec2 centerLocal = tp.ToLocal(tc.Position);

        // Find the edge with the maximum separation from the circle center.
        int bestEdge = 0;
        float bestSep = -float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Vec2 a = verts[i];
            Vec2 b = verts[(i + 1) % count];
            Vec2 normal = OutwardNormal(b - a);
            float sep = Vec2.Dot(normal, centerLocal - a);
            if (sep > circle.Radius) return false;
            if (sep > bestSep)
            {
                bestSep = sep;
                bestEdge = i;
            }
        }

        manifold.PointCount = 1;
        manifold.FeatureId0 = (uint)bestEdge;

        if (bestSep <= Epsilon)
        {
            // Center is inside the polygon (or on its boundary): push out along the edge normal.
            manifold.Normal = tp.R.Mul(OutwardNormal(verts[(bestEdge + 1) % count] - verts[bestEdge]));
            manifold.Point0 = tc.Position;
            manifold.Penetration0 = circle.Radius - bestSep;
            return true;
        }

        Vec2 v0 = verts[bestEdge];
        Vec2 v1 = verts[(bestEdge + 1) % count];

        // Face region vs vertex regions (Voronoi area around the edge).
        float u1 = Vec2.Dot(centerLocal - v0, v1 - v0);
        float u2 = Vec2.Dot(centerLocal - v1, v0 - v1);

        if (u1 <= 0f)
            return VertexRegion(circle, tc, tp, v0, out manifold);
        if (u2 <= 0f)
            return VertexRegion(circle, tc, tp, v1, out manifold);

        // Face region: contact point is the projection of the center onto the edge.
        Vec2 normalLocal = OutwardNormal(v1 - v0);
        manifold.Normal = tp.R.Mul(normalLocal);
        manifold.Point0 = tp.ToWorld(centerLocal - normalLocal * bestSep);
        manifold.Penetration0 = circle.Radius - bestSep;
        return true;
    }

    /// <summary>Polygon vs polygon via SAT with reference/incident face clipping. Normal points A -> B.</summary>
    public static bool CollidePolygons(PolygonShape a, Transform ta, PolygonShape b, Transform tb, out Manifold manifold)
    {
        manifold = default;

        int na = a.Vertices.Count;
        int nb = b.Vertices.Count;
        var va = new Vec2[na];
        var vb = new Vec2[nb];
        for (int i = 0; i < na; i++) va[i] = ta.ToWorld(a.Vertices[i]);
        for (int i = 0; i < nb; i++) vb[i] = tb.ToWorld(b.Vertices[i]);

        var (sepA, edgeA) = FindMaxSeparation(va, vb);
        if (sepA > 0f) return false;
        var (sepB, edgeB) = FindMaxSeparation(vb, va);
        if (sepB > 0f) return false;

        // Reference face: prefer polygon A when the separations are comparable
        // (keeps contact normal orientation stable frame to frame).
        bool flip;
        int refEdge;
        if (sepB > sepA + ClipTolerance)
        {
            flip = true;
            refEdge = edgeB;
        }
        else
        {
            flip = false;
            refEdge = edgeA;
        }

        Vec2[] refVerts = flip ? vb : va;
        Vec2[] incVerts = flip ? va : vb;
        int nRef = refVerts.Length;
        int nInc = incVerts.Length;

        Vec2 r0 = refVerts[refEdge];
        Vec2 r1 = refVerts[(refEdge + 1) % nRef];
        Vec2 edgeDir = (r1 - r0).Normalized();
        Vec2 refNormal = OutwardNormal(edgeDir);

        // Incident edge: the face whose normal is most anti-parallel to the reference normal.
        int incEdge = 0;
        float minDot = float.MaxValue;
        for (int i = 0; i < nInc; i++)
        {
            Vec2 n = OutwardNormal(incVerts[(i + 1) % nInc] - incVerts[i]);
            float d = Vec2.Dot(n, refNormal);
            if (d < minDot)
            {
                minDot = d;
                incEdge = i;
            }
        }

        uint baseId = ((uint)refEdge << 16) | ((uint)incEdge << 2);
        var c0 = new ClipVertex { P = incVerts[incEdge], Id = baseId };
        var c1 = new ClipVertex { P = incVerts[(incEdge + 1) % nInc], Id = baseId | 1u };

        // Clip the incident edge against the two side planes of the reference face.
        var clipA = new ClipVertex[2];
        var clipB = new ClipVertex[2];
        int n1 = ClipSegment(clipA, c0, c1, -edgeDir, Vec2.Dot(-edgeDir, r0), baseId);
        if (n1 < 2) return false;
        int n2 = ClipSegment(clipB, clipA[0], clipA[1], edgeDir, Vec2.Dot(edgeDir, r1), baseId);
        if (n2 < 2) return false;

        // Keep points that penetrate behind the reference face.
        manifold.Normal = flip ? -refNormal : refNormal;
        int pointCount = 0;
        for (int i = 0; i < 2; i++)
        {
            float separation = Vec2.Dot(refNormal, clipB[i].P - r0);
            if (separation > 0f) continue;

            if (pointCount == 0)
            {
                manifold.Point0 = clipB[i].P;
                manifold.Penetration0 = -separation;
                manifold.FeatureId0 = clipB[i].Id;
                pointCount = 1;
            }
            else
            {
                manifold.Point1 = clipB[i].P;
                manifold.Penetration1 = -separation;
                manifold.FeatureId1 = clipB[i].Id;
                pointCount = 2;
            }
        }
        manifold.PointCount = pointCount;

        // Rare: two clip intersections from the same edge pair can share an id
        // (both endpoints clipped away). Disambiguate deterministically by
        // projection order along the reference face so warm starting stays stable.
        if (pointCount == 2 && manifold.FeatureId0 == manifold.FeatureId1)
        {
            if (Vec2.Dot(manifold.Point0, edgeDir) <= Vec2.Dot(manifold.Point1, edgeDir))
            {
                manifold.FeatureId0 = baseId | 2u;
                manifold.FeatureId1 = baseId | 3u;
            }
            else
            {
                manifold.FeatureId0 = baseId | 3u;
                manifold.FeatureId1 = baseId | 2u;
            }
        }

        return pointCount > 0;
    }

    // --- helpers ---

    private struct ClipVertex
    {
        public Vec2 P;
        public uint Id;
    }

    /// <summary>Clips segment (v0, v1) against the plane dot(normal, p) = offset, keeping dot(normal, p) <= offset.</summary>
    private static int ClipSegment(ClipVertex[] output, ClipVertex v0, ClipVertex v1, Vec2 normal, float offset, uint baseId)
    {
        int n = 0;
        float d0 = Vec2.Dot(normal, v0.P) - offset;
        float d1 = Vec2.Dot(normal, v1.P) - offset;
        if (d0 <= 0f) output[n++] = v0;
        if (d1 <= 0f) output[n++] = v1;
        if (d0 * d1 < 0f)
        {
            float t = d0 / (d0 - d1);
            uint tag = t < 0.5f ? 2u : 3u;
            output[n++] = new ClipVertex { P = v0.P + (v1.P - v0.P) * t, Id = baseId | tag };
        }
        return n;
    }

    private static (float Separation, int Edge) FindMaxSeparation(Vec2[] vertsA, Vec2[] vertsB)
    {
        int n = vertsA.Length;
        float best = -float.MaxValue;
        int bestEdge = 0;
        for (int i = 0; i < n; i++)
        {
            Vec2 a = vertsA[i];
            Vec2 b = vertsA[(i + 1) % n];
            Vec2 normal = OutwardNormal(b - a);
            float sep = float.MaxValue;
            for (int j = 0; j < vertsB.Length; j++)
            {
                float s = Vec2.Dot(normal, vertsB[j] - a);
                if (s < sep) sep = s;
            }
            if (sep > best)
            {
                best = sep;
                bestEdge = i;
            }
        }
        return (best, bestEdge);
    }

    private static bool VertexRegion(CircleShape circle, Transform tc, Transform tp, Vec2 vertex, out Manifold manifold)
    {
        manifold = default;
        Vec2 centerLocal = tp.ToLocal(tc.Position);
        Vec2 d = centerLocal - vertex;
        float distSq = d.LengthSquared();
        if (distSq > circle.Radius * circle.Radius)
        {
            manifold = default;
            return false;
        }

        float dist = MathF.Sqrt(distSq);
        Vec2 normalLocal = dist > Epsilon ? d * (1f / dist) : OutwardNormal(tp.R.Mul(Vec2.UnitX)); // degenerate: any normal
        manifold.PointCount = 1;
        manifold.Normal = tp.R.Mul(normalLocal);
        manifold.Point0 = tp.ToWorld(vertex);
        manifold.Penetration0 = circle.Radius - dist;
        return true;
    }

    /// <summary>Outward normal of a CCW polygon edge with the given direction.</summary>
    private static Vec2 OutwardNormal(Vec2 edge) => new Vec2(edge.Y, -edge.X).Normalized();

    /// <summary>Flip a manifold in place: reverse the normal and swap the two point slots.</summary>
    internal static void Flip(ref Manifold m)
    {
        m.Normal = -m.Normal;
        if (m.PointCount == 2)
        {
            (m.Point0, m.Point1) = (m.Point1, m.Point0);
            (m.Penetration0, m.Penetration1) = (m.Penetration1, m.Penetration0);
            (m.FeatureId0, m.FeatureId1) = (m.FeatureId1, m.FeatureId0);
        }
    }
}