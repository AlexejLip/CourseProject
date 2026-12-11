using System.Numerics;

namespace HomeBuilder.Rendering;

public sealed class DepthRasterizer
{
    private readonly RenderFrameBuffer buffer;

    public DepthRasterizer(int width, int height)
        : this(new RenderFrameBuffer(width, height)) { }

    public DepthRasterizer(RenderFrameBuffer buffer) => this.buffer = buffer;

    public int Width => buffer.Width;
    public int Height => buffer.Height;
    public int[] Pixels => buffer.Pixels;

    public void Render(SceneProjection projection)
    {
        buffer.Clear();
        if (projection.IsPerspective)
        {
            for (var i = 0; i < projection.PerspectiveTriangleCount; i++)
            {
                var t = projection.PerspectiveTriangles[i];
                Triangle(t.A, t.B, t.C, t.Za, t.Zb, t.Zc, unchecked((int)t.Color));
            }
            return;
        }
        for (var i = 0; i < projection.VisibleCount; i++)
        {
            var face = projection.Visible[i];
            for (var t = 0; t < face.Triangles.Length; t += 3)
            {
                var a = face.Triangles[t];
                var b = face.Triangles[t + 1];
                var c = face.Triangles[t + 2];
                Triangle(
                    face.Screen[a],
                    face.Screen[b],
                    face.Screen[c],
                    face.VertexDepth[a],
                    face.VertexDepth[b],
                    face.VertexDepth[c],
                    unchecked((int)face.Color)
                );
            }
        }
    }

    private void Triangle(Vector2 a, Vector2 b, Vector2 c, float za, float zb, float zc, int color)
    {
        var area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        if (Math.Abs(area) < .00001f)
            return;
        if (area < 0)
        {
            (b, c) = (c, b);
            (zb, zc) = (zc, zb);
            area = -area;
        }
        var minX = Math.Max(0, (int)MathF.Floor(Math.Min(a.X, Math.Min(b.X, c.X))));
        var maxX = Math.Min(Width - 1, (int)MathF.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))));
        var minY = Math.Max(0, (int)MathF.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y))));
        var maxY = Math.Min(Height - 1, (int)MathF.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))));
        double ax = b.Y - c.Y,
            ay = c.X - b.X,
            ac = (double)b.X * c.Y - (double)b.Y * c.X;
        double bx = c.Y - a.Y,
            by = a.X - c.X,
            bc = (double)c.X * a.Y - (double)c.Y * a.X;
        double cx = a.Y - b.Y,
            cy = b.X - a.X,
            cc = (double)a.X * b.Y - (double)a.Y * b.X;
        var inverse = 1d / ((double)(b.X - a.X) * (c.Y - a.Y) - (double)(b.Y - a.Y) * (c.X - a.X));
        var dzX = (ax * za + bx * zb + cx * zc) * inverse;
        var dzY = (ay * za + by * zb + cy * zc) * inverse;
        var zOrigin = (ac * za + bc * zb + cc * zc) * inverse;
        var depth = buffer.Depth;
        var pixels = buffer.Pixels;
        for (var y = minY; y <= maxY; y++)
        {
            var px = minX + .5f;
            var py = y + .5f;
            var wa = ax * px + ay * py + ac;
            var wb = bx * px + by * py + bc;
            var wc = cx * px + cy * py + cc;
            var z = dzX * px + dzY * py + zOrigin;
            var index = y * Width + minX;
            for (var x = minX; x <= maxX; x++, index++, wa += ax, wb += bx, wc += cx, z += dzX)
            {
                if (wa < -.02f || wb < -.02f || wc < -.02f || z < depth[index])
                    continue;
                if (z == depth[index] && (uint)color > (uint)pixels[index])
                    continue;
                depth[index] = z;
                pixels[index] = color;
            }
        }
    }
}
