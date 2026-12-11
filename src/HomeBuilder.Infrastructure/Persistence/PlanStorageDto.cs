using System.Numerics;
using System.Text.Json.Serialization;
using HomeBuilder.Domain;

namespace HomeBuilder.Infrastructure.Persistence;

public sealed record PointData(float X, float Y)
{
    [JsonIgnore]
    public Vector2 Vector => new(X, Y);

    public static PointData From(Vector2 p) => new(p.X, p.Y);
}

public sealed record WallData(
    Guid Id,
    PointData Start,
    PointData End,
    float Thickness,
    float Height,
    WallMaterial Material
);

public sealed record OpeningData(
    Guid Id,
    Guid WallId,
    string Kind,
    float Offset,
    float Width,
    float Height,
    float SillHeight,
    string StyleId = "standard",
    string ColorHex = "#C3A17B",
    bool OpensInward = true
);

public sealed record FurnitureData(
    Guid Id,
    string Name,
    float Width,
    float Depth,
    float Height,
    FurnitureCategory Category,
    PointData Position,
    float Rotation,
    string CatalogId = "generic",
    string ColorHex = "#82A899",
    float CornerRadius = 0
);

public sealed record LevelData(
    Guid Id,
    string Name,
    float StoreyHeight,
    List<WallData> Walls,
    List<OpeningData> Openings,
    List<FurnitureData> Furniture,
    Dictionary<string, FloorFinish>? Floors
);

public sealed record FileData(
    int Version,
    List<WallData> Walls,
    List<OpeningData> Openings,
    List<FurnitureData> Furniture,
    Dictionary<string, FloorFinish>? Floors = null,
    List<LevelData>? Levels = null,
    int ActiveLevelIndex = 0
);
