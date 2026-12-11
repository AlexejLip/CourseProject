using System.Numerics;

namespace HomeBuilder.Rendering;

public static class MeshTriangulation
{
    public static int[] Triangulate(IReadOnlyList<Vector3> vertices)
    {
        if (vertices.Count < 3)
            return [];
        var origin = vertices[0];
        var normal = Vector3.Zero;
        for (var i = 0; i < vertices.Count; i++)
            normal += Vector3.Cross(
                vertices[i] - origin,
                vertices[(i + 1) % vertices.Count] - origin
            );
        var n = Vector3.Abs(normal);
        var points = vertices
            .Select(p => p - origin)
            .Select(p =>
                n.Z >= n.X && n.Z >= n.Y ? new Vector2(p.X, p.Y)
                : n.Y >= n.X ? new Vector2(p.X, p.Z)
                : new Vector2(p.Y, p.Z)
            )
            .ToArray();
        var polygon = Enumerable.Range(0, vertices.Count).ToList();
        static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
        for (var i = polygon.Count - 1; i >= 0 && polygon.Count >= 3; i--)
        {
            var prev = points[polygon[(i + polygon.Count - 1) % polygon.Count]];
            var at = points[polygon[i]];
            var next = points[polygon[(i + 1) % polygon.Count]];
            if (
                Vector2.DistanceSquared(at, prev) < .0001f
                || Math.Abs(Cross(at - prev, next - at)) < .0001f
            )
                polygon.RemoveAt(i);
        }
        if (polygon.Count < 3)
            return [];
        float area = 0;
        for (var i = 0; i < polygon.Count; i++)
            area += Cross(points[polygon[i]], points[polygon[(i + 1) % polygon.Count]]);
        if (area < 0)
            polygon.Reverse();
        var triangles = new List<int>();
        while (polygon.Count > 3)
        {
            var clipped = false;
            for (var i = 0; i < polygon.Count; i++)
            {
                var a = polygon[(i + polygon.Count - 1) % polygon.Count];
                var b = polygon[i];
                var c = polygon[(i + 1) % polygon.Count];
                if (Cross(points[b] - points[a], points[c] - points[b]) <= .0001f)
                    continue;
                var inside = false;
                foreach (var test in polygon)
                {
                    if (test == a || test == b || test == c)
                        continue;
                    var p = points[test];
                    if (
                        Cross(points[b] - points[a], p - points[a]) >= -.0001f
                        && Cross(points[c] - points[b], p - points[b]) >= -.0001f
                        && Cross(points[a] - points[c], p - points[c]) >= -.0001f
                    )
                    {
                        inside = true;
                        break;
                    }
                }
                if (inside)
                    continue;
                triangles.AddRange([a, b, c]);
                polygon.RemoveAt(i);
                clipped = true;
                break;
            }
            if (!clipped)
                return [];
        }
        triangles.AddRange(polygon);
        return triangles.ToArray();
    }
}
