using System.Numerics;
using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed class SpaceFirstStrategy : ILayoutStrategy
{
    public string Name => "Простор";
    public string Description => "Минимум предметов и широкий проход";

    public IReadOnlyList<FurnitureItem> Generate(Room r)
    {
        var (min, max) = r.Bounds;
        return
        [
            Make("Диван", 2200, 950, FurnitureCategory.Seating, new(min.X + 800, min.Y + 700)),
            Make("Стол", 1000, 700, FurnitureCategory.Work, new(max.X - 900, max.Y - 700)),
        ];
    }

    internal static FurnitureItem Make(string n, float w, float d, FurnitureCategory c, Vector2 p)
    {
        var f = new FurnitureItem(Guid.NewGuid(), n, w, d, 750, c) { Position = p };
        return f;
    }
}
