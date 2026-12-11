using System.Globalization;
using System.Numerics;
using System.Security;
using System.Text;
using System.Text.Json;
using HomeBuilder.Application;
using HomeBuilder.Application.Abstractions;
using HomeBuilder.Domain;

namespace HomeBuilder.Infrastructure.Persistence;

public sealed class JsonPlanRepository : IPlanRepository, IPlanSerializer, IPlanExporter
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string Serialize(PlanDocument d, bool includeView = true) =>
        JsonSerializer.Serialize(
            new FileData(
                4,
                [],
                [],
                [],
                null,
                d.Levels.Select(level => new LevelData(
                        level.Id,
                        level.Name,
                        level.StoreyHeight,
                        level
                            .Walls.Select(w => new WallData(
                                w.Id,
                                PointData.From(w.Start),
                                PointData.From(w.End),
                                w.Thickness,
                                w.Height,
                                w.Material
                            ))
                            .ToList(),
                        level
                            .Openings.Select(o => new OpeningData(
                                o.Id,
                                o.WallId,
                                o is Door ? "door" : "window",
                                o.Offset,
                                o.Width,
                                o.Height,
                                o.SillHeight,
                                o.StyleId,
                                o.ColorHex,
                                o is not Door door || door.OpensInward
                            ))
                            .ToList(),
                        level
                            .Furniture.Select(f => new FurnitureData(
                                f.Id,
                                f.Name,
                                f.Width,
                                f.Depth,
                                f.Height,
                                f.Category,
                                PointData.From(f.Position),
                                f.RotationDegrees,
                                f.CatalogId,
                                f.ColorHex,
                                f.CornerRadius
                            ))
                            .ToList(),
                        new(level.Floors)
                    ))
                    .ToList(),
                includeView ? d.ActiveLevelIndex : 0
            ),
            Options
        );

    public PlanDocument Deserialize(string json)
    {
        var data =
            JsonSerializer.Deserialize<FileData>(json, Options)
            ?? throw new InvalidDataException("Пустой файл плана.");
        if (data.Version == 4)
        {
            if (
                data.Levels is null
                || data.Levels.Count is < 1 or > 20
                || data.ActiveLevelIndex < 0
                || data.ActiveLevelIndex >= data.Levels.Count
            )
                throw new InvalidDataException("Некорректный список этажей.");
            var building = new PlanDocument();
            building.Levels.Clear();
            var ids = new HashSet<Guid>();
            foreach (var level in data.Levels)
            {
                if (
                    level is null
                    || level.Id == Guid.Empty
                    || !ids.Add(level.Id)
                    || string.IsNullOrWhiteSpace(level.Name)
                    || level.Name.Length > 80
                    || !float.IsFinite(level.StoreyHeight)
                    || level.StoreyHeight < 2200
                    || level.StoreyHeight > 10000
                )
                    throw new InvalidDataException("Некорректные параметры этажа.");
                var local = ReadLevel(
                    new(3, level.Walls, level.Openings, level.Furniture, level.Floors)
                );
                local.ActiveLevel.Id = level.Id;
                local.ActiveLevel.Name = level.Name;
                local.ActiveLevel.StoreyHeight = level.StoreyHeight;
                building.Levels.Add(local.ActiveLevel);
            }
            building.ActiveLevelIndex = data.ActiveLevelIndex;
            return building;
        }
        return ReadLevel(data);
    }

    private static PlanDocument ReadLevel(FileData data)
    {
        if (data.Version is not (1 or 2 or 3))
            throw new InvalidDataException("Эта версия файла не поддерживается.");
        if (
            data.Walls is null
            || data.Openings is null
            || data.Furniture is null
            || data.Walls.Count > 2000
            || data.Furniture.Count > 5000
            || data.Openings.Count > 5000
        )
            throw new InvalidDataException("Некорректное содержимое или слишком большой план.");
        static bool Positive(float n) => float.IsFinite(n) && n > 0 && n <= 1_000_000;
        static bool Point(PointData? p) =>
            p is not null
            && float.IsFinite(p.X)
            && float.IsFinite(p.Y)
            && Math.Abs(p.X) <= 1_000_000
            && Math.Abs(p.Y) <= 1_000_000;
        var d = new PlanDocument();
        var ids = new HashSet<Guid>();
        bool Id(Guid id) => id != Guid.Empty && ids.Add(id);
        foreach (var w in data.Walls)
        {
            if (
                w is null
                || !Id(w.Id)
                || !Point(w.Start)
                || !Point(w.End)
                || !Positive(w.Thickness)
                || !Positive(w.Height)
                || !Enum.IsDefined(w.Material)
                || Vector2.Distance(w.Start.Vector, w.End.Vector) < 1
            )
                throw new InvalidDataException("Некорректная стена в файле.");
            d.Walls.Add(new(w.Id, w.Start.Vector, w.End.Vector, w.Thickness, w.Height, w.Material));
        }
        foreach (var o in data.Openings)
        {
            var wall = o is null ? null : d.Walls.Find(w => w.Id == o.WallId);
            if (
                o is null
                || !Id(o.Id)
                || wall is null
                || !Positive(o.Width)
                || !Positive(o.Height)
                || !float.IsFinite(o.Offset)
                || o.Offset < 0
                || o.Offset + o.Width > wall.Length + .1f
                || !float.IsFinite(o.SillHeight)
                || o.SillHeight < 0
                || o.SillHeight + o.Height > wall.Height + .1f
                || o.Kind is not ("door" or "window")
                || !ColorOption.IsValid(o.ColorHex)
                || string.IsNullOrEmpty(o.StyleId)
                || o.StyleId.Length > 80
            )
                throw new InvalidDataException("Некорректный проём в файле.");
            if (
                d.Openings.Any(p =>
                    p.WallId == o.WallId
                    && p.Offset < o.Offset + o.Width
                    && o.Offset < p.Offset + p.Width
                )
            )
                throw new InvalidDataException("Проёмы перекрываются.");
            d.Openings.Add(
                o.Kind == "door"
                    ? new Door(o.Id, o.WallId, o.Offset, o.Width, o.Height, o.OpensInward)
                    {
                        StyleId = o.StyleId,
                        ColorHex = o.ColorHex,
                    }
                    : new Window(o.Id, o.WallId, o.Offset, o.Width, o.Height, o.SillHeight)
                    {
                        StyleId = o.StyleId,
                        ColorHex = o.ColorHex,
                    }
            );
        }
        foreach (var f in data.Furniture)
        {
            if (
                f is null
                || !Id(f.Id)
                || string.IsNullOrWhiteSpace(f.Name)
                || f.Name.Length > 200
                || !Positive(f.Width)
                || !Positive(f.Depth)
                || !Positive(f.Height)
                || !Point(f.Position)
                || !float.IsFinite(f.Rotation)
                || !Enum.IsDefined(f.Category)
                || !ColorOption.IsValid(f.ColorHex)
                || string.IsNullOrEmpty(f.CatalogId)
                || f.CatalogId.Length > 80
            )
                throw new InvalidDataException("Некорректная мебель в файле.");
            if (
                !float.IsFinite(f.CornerRadius)
                || f.CornerRadius < 0
                || f.CornerRadius > Math.Min(f.Width, f.Depth) / 2
            )
                throw new InvalidDataException("Некорректный радиус мебели.");
            d.Furniture.Add(
                new(f.Id, f.Name, f.Width, f.Depth, f.Height, f.Category)
                {
                    Position = f.Position.Vector,
                    RotationDegrees = f.Rotation,
                    CatalogId = f.CatalogId,
                    ColorHex = f.ColorHex,
                    CornerRadius = f.CornerRadius,
                }
            );
        }
        if (data.Floors is not null)
        {
            if (data.Floors.Count > 2000)
                throw new InvalidDataException("Слишком много покрытий пола.");
            foreach (var (key, finish) in data.Floors)
            {
                if (
                    key.Length > 200_000
                    || finish is null
                    || string.IsNullOrWhiteSpace(finish.Name)
                    || finish.Name.Length > 100
                    || !ColorOption.IsValid(finish.ColorHex)
                    || !Enum.IsDefined(finish.Pattern)
                )
                    throw new InvalidDataException("Некорректный материал пола.");
                d.Floors[key] = finish;
            }
        }
        d.RefreshRooms();
        return d;
    }

    public void CopyTo(PlanDocument source, PlanDocument target)
    {
        if (ReferenceEquals(source, target))
            return;
        target.Levels.Clear();
        target.Levels.AddRange(source.Levels);
        target.ActiveLevelIndex = source.ActiveLevelIndex;
    }

    public void SaveAtomic(string path, string content)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, content, new UTF8Encoding(false));
            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }

    public Task SaveAsync(
        PlanDocument plan,
        string path,
        CancellationToken cancellationToken = default
    )
    {
        SaveAtomic(path, Serialize(plan));
        return Task.CompletedTask;
    }

    public async Task<PlanDocument> LoadAsync(
        string path,
        CancellationToken cancellationToken = default
    )
    {
        var json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        return Deserialize(json);
    }

    public string ExportSvg(PlanDocument d)
    {
        static string N(float n) => n.ToString("0.##", CultureInfo.InvariantCulture);
        static string P(IEnumerable<Vector2> points) =>
            string.Join(" ", points.Select(p => $"{N(p.X)},{N(p.Y)}"));
        var points = d
            .Walls.SelectMany(w => new[] { w.Start, w.End })
            .Concat(d.Furniture.SelectMany(f => f.Corners))
            .ToArray();
        var min =
            points.Length == 0
                ? Vector2.Zero
                : new Vector2(points.Min(p => p.X), points.Min(p => p.Y));
        var max =
            points.Length == 0
                ? new Vector2(4200, 3200)
                : new Vector2(points.Max(p => p.X), points.Max(p => p.Y));
        var b = new StringBuilder(
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"{N(min.X - 500)} {N(min.Y - 500)} {N(max.X - min.X + 1000)} {N(max.Y - min.Y + 1000)}\"><rect x=\"{N(min.X - 500)}\" y=\"{N(min.Y - 500)}\" width=\"{N(max.X - min.X + 1000)}\" height=\"{N(max.Y - min.Y + 1000)}\" fill=\"white\"/>"
        );
        foreach (var r in d.Rooms)
            b.Append($"<polygon points=\"{P(r.Boundary)}\" fill=\"{d.FloorFor(r).ColorHex}\"/>");
        foreach (var w in d.Walls)
            b.Append(
                $"<line x1=\"{N(w.Start.X)}\" y1=\"{N(w.Start.Y)}\" x2=\"{N(w.End.X)}\" y2=\"{N(w.End.Y)}\" stroke=\"#273c40\" stroke-width=\"{N(w.Thickness)}\"/>"
            );
        foreach (var o in d.Openings)
        {
            var w = d.Walls.First(x => x.Id == o.WallId);
            var a = w.Start + w.Direction * o.Offset;
            var z = a + w.Direction * o.Width;
            b.Append(
                $"<line x1=\"{N(a.X)}\" y1=\"{N(a.Y)}\" x2=\"{N(z.X)}\" y2=\"{N(z.Y)}\" stroke=\"white\" stroke-width=\"{N(w.Thickness + 8)}\"/><line x1=\"{N(a.X)}\" y1=\"{N(a.Y)}\" x2=\"{N(z.X)}\" y2=\"{N(z.Y)}\" stroke=\"{(o is Door ? "#b28a5b" : "#42a8c4")}\" stroke-width=\"25\"/>"
            );
        }
        foreach (var f in d.Furniture)
            b.Append(
                $"<polygon points=\"{P(f.Footprint)}\" fill=\"{f.ColorHex}\" stroke=\"#56887c\" stroke-width=\"15\"/><text x=\"{N(f.Position.X)}\" y=\"{N(f.Position.Y)}\" font-family=\"sans-serif\" font-size=\"90\" text-anchor=\"middle\">{SecurityElement.Escape(f.Name)}</text>"
            );
        return b.Append("</svg>").ToString();
    }
}
