using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed class LayoutGenerator(IEnumerable<ILayoutStrategy>? strategies = null)
{
    public IReadOnlyList<(
        string Name,
        string Description,
        IReadOnlyList<FurnitureItem> Items
    )> Generate(Room room) =>
        (
            strategies
            ?? [new SpaceFirstStrategy(), new StorageFirstStrategy(), new BalancedStrategy()]
        )
            .Select(s => (s.Name, s.Description, s.Generate(room)))
            .ToArray();

    public IReadOnlyList<(
        string Name,
        string Description,
        IReadOnlyList<FurnitureItem> Items
    )> Generate(Room room, RoomType kind) =>
        Generate(room)
            .Select(plan =>
                (
                    plan.Name,
                    plan.Description,
                    (IReadOnlyList<FurnitureItem>)
                        plan.Items.Select((item, index) => Adapt(item, index, kind)).ToArray()
                )
            )
            .ToArray();

    private static FurnitureItem Adapt(FurnitureItem item, int index, RoomType kind)
    {
        var replacement = kind switch
        {
            RoomType.Bedroom when index == 0 => (
                "Кровать",
                1800f,
                2000f,
                FurnitureCategory.Sleeping
            ),
            RoomType.Kitchen when index == 0 => (
                "Кухонный остров",
                1600f,
                900f,
                FurnitureCategory.Kitchen
            ),
            RoomType.Office when index == 0 => (
                "Рабочий стол",
                1400f,
                750f,
                FurnitureCategory.Work
            ),
            _ => (item.Name, item.Width, item.Depth, item.Category),
        };
        return new FurnitureItem(
            item.Id,
            replacement.Item1,
            replacement.Item2,
            replacement.Item3,
            item.Height,
            replacement.Item4
        )
        {
            Position = item.Position,
            RotationDegrees = item.RotationDegrees,
            Clearance = item.Clearance,
        };
    }
}
