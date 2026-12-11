using System.Globalization;
using System.Numerics;

namespace HomeBuilder.Domain;

public sealed class Room(Guid id, IReadOnlyList<Vector2> boundary, string name = "Комната")
{
    public Guid Id { get; } = id;
    public string Name { get; set; } = name;
    public IReadOnlyList<Vector2> Boundary { get; } = boundary;
    public double AreaSquareMeters => Math.Abs(SignedArea(Boundary)) / 1_000_000d;
    public double PerimeterMeters =>
        Boundary.Select((p, i) => Vector2.Distance(p, Boundary[(i + 1) % Boundary.Count])).Sum()
        / 1000d;
    public (Vector2 Min, Vector2 Max) Bounds
    {
        get
        {
            if (Boundary.Count == 0)
                return (Vector2.Zero, Vector2.Zero);
            return (
                new(Boundary.Min(p => p.X), Boundary.Min(p => p.Y)),
                new(Boundary.Max(p => p.X), Boundary.Max(p => p.Y))
            );
        }
    }

    public static double SignedArea(IReadOnlyList<Vector2> points)
    {
        double area = 0;
        for (var i = 0; i < points.Count; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Count];
            area += a.X * b.Y - b.X * a.Y;
        }
        return area / 2;
    }

    public static string Key(Room room) =>
        string.Join(
            ";",
            room.Boundary.Select(p =>
                    $"{p.X.ToString("0.0", CultureInfo.InvariantCulture)},{p.Y.ToString("0.0", CultureInfo.InvariantCulture)}"
                )
                .Order(StringComparer.Ordinal)
        );
}
