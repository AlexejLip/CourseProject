namespace HomeBuilder.Domain;

public abstract record Opening(
    Guid Id,
    Guid WallId,
    float Offset,
    float Width,
    float Height,
    float SillHeight = 0
)
{
    public string StyleId { get; init; } = "standard";
    public string ColorHex { get; init; } = "#C3A17B";
}

public sealed record Door(
    Guid Id,
    Guid WallId,
    float Offset,
    float Width = 900,
    float Height = 2100,
    bool OpensInward = true
) : Opening(Id, WallId, Offset, Width, Height);

public sealed record Window(
    Guid Id,
    Guid WallId,
    float Offset,
    float Width = 1200,
    float Height = 1400,
    float SillHeight = 900
) : Opening(Id, WallId, Offset, Width, Height, SillHeight);
