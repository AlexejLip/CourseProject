using System.Globalization;
using System.Numerics;
using HomeBuilder.Domain;

namespace HomeBuilder.Rendering;

public sealed class SceneProjection
{
    public sealed class Face
    {
        public required Vector3[] Vertices { get; init; }
        public required Vector2[] Screen { get; init; }
        public required float[] VertexDepth { get; init; }
        public required Vector3[] Camera { get; init; }
        public required int[] Triangles { get; init; }
        public required Vector3 Centroid { get; init; }
        public required Vector3? Normal { get; init; }
        public required uint Color { get; init; }
        public required int Layer { get; init; }
        public required bool Detail { get; init; }
        public float Depth { get; internal set; }
    }

    public Face[] Faces { get; }
    public Face[] Visible { get; }
    public int VisibleCount { get; private set; }
    public Vector3 Center { get; }
    public float FitDistance { get; }

    public readonly record struct ProjectedTriangle(
        Vector2 A,
        Vector2 B,
        Vector2 C,
        float Za,
        float Zb,
        float Zc,
        uint Color
    );

    public ProjectedTriangle[] PerspectiveTriangles { get; }
    public int PerspectiveTriangleCount { get; private set; }
    public bool IsPerspective { get; private set; }

    public SceneProjection(IReadOnlyList<SceneFace> scene)
    {
        Faces = new Face[scene.Count];
        Visible = new Face[scene.Count];
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (var i = 0; i < scene.Count; i++)
        {
            var face = scene[i];
            var vertices = face.Points.ToArray();
            var centroid = Vector3.Zero;
            foreach (var p in vertices)
            {
                centroid += p;
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            Faces[i] = new()
            {
                Vertices = vertices,
                Screen = new Vector2[vertices.Length],
                VertexDepth = new float[vertices.Length],
                Camera = new Vector3[vertices.Length],
                Triangles = MeshTriangulation.Triangulate(vertices),
                Centroid = centroid / vertices.Length,
                Normal = face.Normal,
                Color = Shade(face.Color, face.Light),
                Layer = face.Layer,
                Detail = face.Detail,
            };
        }
        PerspectiveTriangles = new ProjectedTriangle[Faces.Sum(f => f.Triangles.Length / 3) * 2];
        Center =
            scene.Count == 0
                ? Vector3.Zero
                : new(
                    (min.X + max.X) / 2,
                    (min.Y + max.Y) / 2,
                    max.Z - min.Z > 4000 ? (min.Z + max.Z) / 2 : 300
                );
        FitDistance =
            scene.Count == 0
                ? 8000
                : Math.Max(
                    3500,
                    Math.Max(Math.Max(max.X - min.X, max.Y - min.Y), (max.Z - min.Z) * 1.2f) * 1.55f
                );
    }

    public void Update(
        float yaw,
        float pitch,
        float width,
        float height,
        float distance,
        Vector2 pan,
        bool fast
    )
    {
        IsPerspective = false;
        PerspectiveTriangleCount = 0;
        VisibleCount = 0;
        var cy = MathF.Cos(yaw);
        var sy = MathF.Sin(yaw);
        var cp = MathF.Cos(pitch);
        var sp = MathF.Sin(pitch);
        var right = new Vector3(cy, -sy, 0);
        var up = new Vector3(-sy * sp, -cy * sp, cp);
        var toward = new Vector3(sy * cp, cy * cp, sp);
        var scale = Math.Min(width, height) / Math.Max(distance, 100);
        var offset = new Vector2(width / 2, height * .56f) + pan;
        foreach (var face in Faces)
        {
            if (fast && face.Detail)
                continue;
            if (face.Normal is { } normal && Vector3.Dot(normal, toward) <= .001f)
                continue;
            face.Depth = Vector3.Dot(face.Centroid, toward);
            var min = new Vector2(float.MaxValue);
            var max = new Vector2(float.MinValue);
            for (var i = 0; i < face.Vertices.Length; i++)
            {
                var p = face.Vertices[i] - Center;
                var screen =
                    offset + new Vector2(Vector3.Dot(p, right), -Vector3.Dot(p, up)) * scale;
                face.Screen[i] = screen;
                min = Vector2.Min(min, screen);
                max = Vector2.Max(max, screen);
                face.VertexDepth[i] = Vector3.Dot(p, toward);
            }
            if (max.X < 0 || max.Y < 0 || min.X > width || min.Y > height)
                continue;
            Visible[VisibleCount++] = face;
        }
    }

    public void UpdatePerspective(
        Vector3 eye,
        float yaw,
        float pitch,
        float width,
        float height,
        bool fast = false
    )
    {
        IsPerspective = true;
        PerspectiveTriangleCount = 0;
        VisibleCount = 0;
        var cy = MathF.Cos(yaw);
        var sy = MathF.Sin(yaw);
        var cp = MathF.Cos(pitch);
        var sp = MathF.Sin(pitch);
        var right = new Vector3(cy, -sy, 0);
        var up = new Vector3(-sy * sp, -cy * sp, cp);
        var forward = new Vector3(sy * cp, cy * cp, sp);
        var focal = height / (2 * MathF.Tan(70 * MathF.PI / 360));
        Span<Vector3> clipped = stackalloc Vector3[4];
        foreach (var face in Faces)
        {
            if (fast && face.Detail)
                continue;
            if (face.Normal is { } normal && Vector3.Dot(normal, eye - face.Centroid) <= .001f)
                continue;
            for (var i = 0; i < face.Vertices.Length; i++)
            {
                var point = face.Vertices[i] - eye;
                face.Camera[i] = new(
                    Vector3.Dot(point, right),
                    Vector3.Dot(point, up),
                    Vector3.Dot(point, forward)
                );
            }
            var before = PerspectiveTriangleCount;
            for (var t = 0; t < face.Triangles.Length; t += 3)
            {
                var a = face.Camera[face.Triangles[t]];
                var b = face.Camera[face.Triangles[t + 1]];
                var c = face.Camera[face.Triangles[t + 2]];
                var count = ClipNear(a, b, c, clipped);
                for (var i = 1; i < count - 1; i++)
                {
                    a = clipped[0];
                    b = clipped[i];
                    c = clipped[i + 1];
                    var pa = Project(a);
                    var pb = Project(b);
                    var pc = Project(c);
                    if (
                        Math.Max(pa.X, Math.Max(pb.X, pc.X)) < 0
                        || Math.Min(pa.X, Math.Min(pb.X, pc.X)) > width
                        || Math.Max(pa.Y, Math.Max(pb.Y, pc.Y)) < 0
                        || Math.Min(pa.Y, Math.Min(pb.Y, pc.Y)) > height
                    )
                        continue;
                    PerspectiveTriangles[PerspectiveTriangleCount++] = new(
                        pa,
                        pb,
                        pc,
                        1 / a.Z,
                        1 / b.Z,
                        1 / c.Z,
                        face.Color
                    );
                }
            }
            if (PerspectiveTriangleCount > before)
                Visible[VisibleCount++] = face;
        }
        Vector2 Project(Vector3 p) =>
            new(width / 2 + p.X * focal / p.Z, height / 2 - p.Y * focal / p.Z);
    }

    private static int ClipNear(Vector3 a, Vector3 b, Vector3 c, Span<Vector3> result)
    {
        var count = 0;
        var previous = c;
        for (var i = 0; i < 3; i++)
        {
            var current =
                i == 0 ? a
                : i == 1 ? b
                : c;
            var currentInside = current.Z >= GeometryMath.NearPlane;
            var previousInside = previous.Z >= GeometryMath.NearPlane;
            if (currentInside != previousInside)
            {
                var t = (GeometryMath.NearPlane - previous.Z) / (current.Z - previous.Z);
                result[count++] = Vector3.Lerp(previous, current, t) with
                {
                    Z = GeometryMath.NearPlane,
                };
            }
            if (currentInside)
                result[count++] = current;
            previous = current;
        }
        return count;
    }

    private static uint Shade(string hex, float light)
    {
        var color = uint.Parse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var f = Math.Clamp(light, .45f, 1.3f);
        var r = (uint)Math.Clamp(((color >> 16) & 255) * f, 0, 255);
        var g = (uint)Math.Clamp(((color >> 8) & 255) * f, 0, 255);
        var b = (uint)Math.Clamp((color & 255) * f, 0, 255);
        return 0xFF000000 | r << 16 | g << 8 | b;
    }
}
