using System.Numerics;

namespace HomeBuilder.Domain;

public sealed class FurnitureItem(
    Guid id,
    string name,
    float width,
    float depth,
    float height,
    FurnitureCategory category
)
{
    public Guid Id { get; } = id;
    public string Name { get; set; } = name;
    public float Width { get; set; } = width;
    public float Depth { get; set; } = depth;
    public float Height { get; set; } = height;
    public float RotationDegrees { get; set; }
    public Vector2 Position { get; set; }
    public FurnitureCategory Category { get; } = category;
    public float Clearance { get; set; } = 700;
    public string CatalogId { get; set; } = "generic";
    public string ColorHex { get; set; } = "#82A899";
    public float CornerRadius { get; set; }
    public IReadOnlyList<Vector2> Footprint
    {
        get
        {
            var radius = Math.Clamp(CornerRadius, 0, Math.Min(Width, Depth) / 2);
            if (radius < 1)
                return Corners;
            var points = new List<Vector2>();
            var a = RotationDegrees * MathF.PI / 180;
            var cs = MathF.Cos(a);
            var sn = MathF.Sin(a);
            for (var corner = 0; corner < 4; corner++)
            {
                var center = corner switch
                {
                    0 => new Vector2(Width / 2 - radius, Depth / 2 - radius),
                    1 => new Vector2(-Width / 2 + radius, Depth / 2 - radius),
                    2 => new Vector2(-Width / 2 + radius, -Depth / 2 + radius),
                    _ => new Vector2(Width / 2 - radius, -Depth / 2 + radius),
                };
                for (var i = 0; i <= 5; i++)
                {
                    var t = (corner * 90 + i * 18) * MathF.PI / 180;
                    var p = center + new Vector2(MathF.Cos(t), MathF.Sin(t)) * radius;
                    points.Add(Position + new Vector2(p.X * cs - p.Y * sn, p.X * sn + p.Y * cs));
                }
            }
            return points;
        }
    }
    public IReadOnlyList<Vector2> Corners
    {
        get
        {
            var r = RotationDegrees * MathF.PI / 180;
            var c = MathF.Cos(r);
            var s = MathF.Sin(r);
            return new[]
            {
                new Vector2(-Width / 2, -Depth / 2),
                new Vector2(Width / 2, -Depth / 2),
                new Vector2(Width / 2, Depth / 2),
                new Vector2(-Width / 2, Depth / 2),
            }
                .Select(p => Position + new Vector2(p.X * c - p.Y * s, p.X * s + p.Y * c))
                .ToArray();
        }
    }
}
