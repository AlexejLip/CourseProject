using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed class BalancedStrategy : ILayoutStrategy
{
    public string Name => "Симметрия";
    public string Description => "Сбалансированная парная композиция";

    public IReadOnlyList<FurnitureItem> Generate(Room r)
    {
        var (min, max) = r.Bounds;
        var cx = (min.X + max.X) / 2;
        return
        [
            SpaceFirstStrategy.Make(
                "Диван",
                2100,
                900,
                FurnitureCategory.Seating,
                new(cx, min.Y + 900)
            ),
            SpaceFirstStrategy.Make(
                "Кресло",
                850,
                850,
                FurnitureCategory.Seating,
                new(cx - 1450, min.Y + 900)
            ),
            SpaceFirstStrategy.Make(
                "Кресло",
                850,
                850,
                FurnitureCategory.Seating,
                new(cx + 1450, min.Y + 900)
            ),
            SpaceFirstStrategy.Make(
                "Стол",
                1100,
                650,
                FurnitureCategory.Work,
                new(cx, max.Y - 700)
            ),
        ];
    }
}
