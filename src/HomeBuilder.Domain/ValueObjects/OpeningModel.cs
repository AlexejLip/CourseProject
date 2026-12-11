namespace HomeBuilder.Domain;

public sealed record OpeningModel(
    string Id,
    string Name,
    bool IsDoor,
    float Width,
    float Height,
    float Sill = 0
)
{
    public override string ToString() => Name;
}
