using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed class StorageFirstStrategy : ILayoutStrategy
{
    public string Name => "Хранение";
    public string Description => "Дополнительные места хранения вдоль стен";

    public IReadOnlyList<FurnitureItem> Generate(Room r)
    {
        var (min, max) = r.Bounds;
        return
        [
            SpaceFirstStrategy.Make(
                "Шкаф",
                1800,
                600,
                FurnitureCategory.Storage,
                new((min.X + max.X) / 2, min.Y + 400)
            ),
            SpaceFirstStrategy.Make(
                "Диван",
                2000,
                900,
                FurnitureCategory.Seating,
                new(min.X + 900, max.Y - 800)
            ),
            SpaceFirstStrategy.Make(
                "Стол",
                1200,
                700,
                FurnitureCategory.Work,
                new(max.X - 800, min.Y + 1300)
            ),
        ];
    }
}
