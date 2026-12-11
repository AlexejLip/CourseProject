using System.Numerics;

namespace HomeBuilder.Domain;

public static class GeometryMath
{
    public const float NearPlane = 60;

    public static bool ContainsPoint(Vector2 p, IReadOnlyList<Vector2> polygon)
    {
        var inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            if (DistanceToSegment(p, polygon[j], polygon[i]) < .01f)
                return true;
            if (
                (polygon[i].Y > p.Y) != (polygon[j].Y > p.Y)
                && p.X
                    < (polygon[j].X - polygon[i].X)
                        * (p.Y - polygon[i].Y)
                        / (polygon[j].Y - polygon[i].Y)
                        + polygon[i].X
            )
                inside = !inside;
        }
        return inside;
    }

    public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var d = b - a;
        var len = d.LengthSquared();
        if (len < 0.001f)
            return Vector2.Distance(p, a);
        var t = Math.Clamp(Vector2.Dot(p - a, d) / len, 0, 1);
        return Vector2.Distance(p, a + t * d);
    }

    public static bool PolygonsIntersect(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b)
    {
        if (a.Count < 3 || b.Count < 3)
            return false;
        foreach (var polygon in new[] { a, b })
            for (var i = 0; i < polygon.Count; i++)
            {
                var edge = polygon[(i + 1) % polygon.Count] - polygon[i];
                if (edge.LengthSquared() < .0001f)
                    continue;
                var axis = Vector2.Normalize(new(-edge.Y, edge.X));
                var pa = a.Select(p => Vector2.Dot(p, axis));
                var pb = b.Select(p => Vector2.Dot(p, axis));
                if (pa.Max() < pb.Min() || pb.Max() < pa.Min())
                    return false;
            }
        return true;
    }
}
