using System.Text.Json;
using System.Text.Json.Serialization;
using HomeBuilder.Domain;

namespace HomeBuilder.Infrastructure.Catalog;

public sealed class EmbeddedInteriorCatalog : ICatalogProvider
{
    private const string ResourceName = "HomeBuilder.Infrastructure.Catalog.catalog.json";
    private static readonly JsonSerializerOptions Options = CreateOptions();
    private static readonly Lazy<EmbeddedInteriorCatalog> Lazy = new(() => new());

    public static EmbeddedInteriorCatalog Instance => Lazy.Value;

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    public EmbeddedInteriorCatalog()
    {
        using var stream =
            typeof(EmbeddedInteriorCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("catalog.json не найден в ресурсах сборки.");
        var data =
            JsonSerializer.Deserialize<CatalogData>(stream, Options)
            ?? throw new InvalidDataException("catalog.json пуст.");
        Furniture = data
            .Furniture.Select(f => new FurnitureSpec(
                f.Id,
                f.Family,
                f.Name,
                f.Width,
                f.Depth,
                f.Height,
                f.Category,
                f.ColorHex,
                f.CornerRadius
            ))
            .ToArray();
        Floors = data
            .Floors.Select(f => new FloorOption(f.Id, f.Name, f.ColorHex, f.Pattern))
            .ToArray();
        Colors = data.Colors.Select(c => new ColorOption(c.Name, c.Hex)).ToArray();
        Doors = data
            .Doors.Select(o => new OpeningModel(o.Id, o.Name, o.IsDoor, o.Width, o.Height, o.Sill))
            .ToArray();
        Windows = data
            .Windows.Select(o => new OpeningModel(
                o.Id,
                o.Name,
                o.IsDoor,
                o.Width,
                o.Height,
                o.Sill
            ))
            .ToArray();
    }

    public IReadOnlyList<FurnitureSpec> Furniture { get; }
    public IReadOnlyList<FloorOption> Floors { get; }
    public IReadOnlyList<ColorOption> Colors { get; }
    public IReadOnlyList<OpeningModel> Doors { get; }
    public IReadOnlyList<OpeningModel> Windows { get; }

    public FurnitureSpec Model(string id) => Furniture.First(f => f.Id == id);

    public bool IsColor(string? value) => ColorOption.IsValid(value);
}

file sealed record CatalogData(
    List<ColorDto> Colors,
    List<FloorDto> Floors,
    List<OpeningDto> Doors,
    List<OpeningDto> Windows,
    List<FurnitureDto> Furniture
);

file sealed record ColorDto(string Name, string Hex);

file sealed record FloorDto(string Id, string Name, string ColorHex, FloorPattern Pattern);

file sealed record OpeningDto(
    string Id,
    string Name,
    bool IsDoor,
    float Width,
    float Height,
    float Sill
);

file sealed record FurnitureDto(
    string Id,
    string Family,
    string Name,
    float Width,
    float Depth,
    float Height,
    FurnitureCategory Category,
    string ColorHex,
    float CornerRadius
);
