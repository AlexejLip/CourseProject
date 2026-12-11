using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public interface ILayoutStrategy
{
    string Name { get; }
    string Description { get; }
    IReadOnlyList<FurnitureItem> Generate(Room room);
}
