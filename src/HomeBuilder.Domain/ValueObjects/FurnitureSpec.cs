using System.Numerics;

namespace HomeBuilder.Domain;

public sealed record FurnitureSpec(
    string Id,
    string Family,
    string Name,
    float Width,
    float Depth,
    float Height,
    FurnitureCategory Category,
    string ColorHex,
    float CornerRadius = 0
)
{
    public FurnitureItem Create(Vector2 position) =>
        new(Guid.NewGuid(), Name, Width, Depth, Height, Category)
        {
            CatalogId = Id,
            ColorHex = ColorHex,
            Position = position,
            CornerRadius = CornerRadius,
        };

    public string Dimensions => $"{Width:F0} × {Depth:F0} × {Height:F0} мм";

    public string Symbol =>
        Category switch
        {
            FurnitureCategory.Sleeping => "▰",
            FurnitureCategory.Storage => "▥",
            FurnitureCategory.Seating => "▣",
            FurnitureCategory.Decor => "✿",
            FurnitureCategory.Bathroom => "◡",
            FurnitureCategory.Appliances => "▤",
            _ => "▦",
        };

    public override string ToString() => Name;
}
