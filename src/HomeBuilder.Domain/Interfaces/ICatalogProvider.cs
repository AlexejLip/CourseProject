namespace HomeBuilder.Domain;

public interface ICatalogProvider
{
    IReadOnlyList<FurnitureSpec> Furniture { get; }
    IReadOnlyList<FloorOption> Floors { get; }
    IReadOnlyList<ColorOption> Colors { get; }
    IReadOnlyList<OpeningModel> Doors { get; }
    IReadOnlyList<OpeningModel> Windows { get; }

    FurnitureSpec Model(string id);
    bool IsColor(string? value);
}
