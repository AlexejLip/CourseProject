using System.Numerics;
using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public static class SmartLayout
{
    private sealed record Need(string Model, string Role, bool Required = false);

    private sealed record Candidate(Vector2 Position, float Rotation, double Score);

    private static readonly float[] Rotations = [0, 90, 180, 270];

    public static LayoutProposal Generate(
        PlanDocument document,
        Room room,
        RoomType kind,
        string style,
        ICatalogProvider catalog
    )
    {
        var needs = kind switch
        {
            RoomType.Bedroom => new List<Need>
            {
                new("bed-double", "bed", true),
                new("nightstand", "bedside"),
                new("wardrobe", "storage"),
                new("nightstand", "bedside"),
            },
            RoomType.Kitchen =>
            [
                new("kitchen-line", "kitchen", true),
                new("dining", "dining"),
                new("island", "island"),
            ],
            RoomType.Office =>
            [
                new("desk", "desk", true),
                new("chair-office", "deskchair"),
                new("shelf", "storage"),
                new("armchair", "seat"),
            ],
            _ =>
            [
                new("sofa-3", "sofa", true),
                new("coffee", "coffee"),
                new("tv-unit", "tv"),
                new("armchair", "seat"),
            ],
        };
        if (style == "Хранение")
            needs.Add(new("wardrobe", "storage"));
        if (style == "Простор")
            needs.RemoveAll(n =>
                n.Role == "seat"
                || n.Role == "island"
                || n.Role == "bedside" && needs.IndexOf(n) > 2
            );
        var existing = document
            .Furniture.Where(f => GeometryMath.ContainsPoint(f.Position, room.Boundary))
            .ToList();
        var primaryCategory = kind switch
        {
            RoomType.Bedroom => FurnitureCategory.Sleeping,
            RoomType.Kitchen => FurnitureCategory.Kitchen,
            RoomType.Office => FurnitureCategory.Work,
            _ => FurnitureCategory.Seating,
        };
        var anchor = existing.FirstOrDefault(f => f.Category == primaryCategory);
        if (anchor is not null)
            needs.RemoveAll(n => n.Required);
        var placed = new List<FurnitureItem>();
        var (min, max) = room.Bounds;
        var center = (min + max) / 2;
        var step = Math.Max(200, Math.Max(max.X - min.X, max.Y - min.Y) / 38);
        var blockedDoors = DoorZones(document, room);
        var windows = document
            .Openings.OfType<Window>()
            .Select(o => (Opening: o, Wall: document.Walls.Find(w => w.Id == o.WallId)))
            .Where(p => p.Wall is not null)
            .ToArray();
        foreach (var need in needs)
        {
            var model = catalog.Model(need.Model);
            if (need.Role == "sofa" && room.AreaSquareMeters < 16)
                model = catalog.Model("sofa-2");
            if (need.Role == "bed" && room.AreaSquareMeters < 10)
                model = catalog.Model("bed-single");
            var item = model.Create(Vector2.Zero);
            Candidate? best = null;
            foreach (var rotation in Rotations)
            {
                item.RotationDegrees = rotation;
                for (var y = min.Y + 150; y < max.Y; y += step)
                for (var x = min.X + 150; x < max.X; x += step)
                {
                    item.Position = new(x, y);
                    if (!Fits(document, room, item, existing.Concat(placed), blockedDoors))
                        continue;
                    if (
                        (need.Role is "storage" or "tv")
                        && windows.Any(p =>
                            p.Opening.SillHeight < item.Height
                            && NearOpening(item, p.Opening, p.Wall!, 500)
                        )
                    )
                        continue;
                    var back = Back(item);
                    var wallDistance = room
                        .Boundary.Select(
                            (p, i) =>
                                GeometryMath.DistanceToSegment(
                                    back,
                                    p,
                                    room.Boundary[(i + 1) % room.Boundary.Count]
                                )
                        )
                        .Min();
                    double score = Vector2.Distance(item.Position, center) * .08;
                    if (need.Role is "sofa" or "bed" or "storage" or "kitchen" or "tv")
                        score += wallDistance * 4;
                    if (need.Role == "desk")
                        score +=
                            wallDistance * 1.2
                            + windows
                                .Select(p =>
                                    Vector2.Distance(
                                        item.Position,
                                        p.Wall!.Start
                                            + p.Wall.Direction
                                                * (p.Opening.Offset + p.Opening.Width / 2)
                                    )
                                )
                                .DefaultIfEmpty(0)
                                .Min() * .7;
                    var primary = anchor ?? placed.FirstOrDefault();
                    if (primary is not null)
                    {
                        var forward = Forward(primary);
                        var relative = item.Position - primary.Position;
                        var frontDistance = Vector2.Dot(relative, forward);
                        var sideDistance = Math.Abs(Cross(relative, forward));
                        var desired = need.Role switch
                        {
                            "coffee" => primary.Depth / 2 + item.Depth / 2 + 400,
                            "tv" => primary.Depth / 2 + item.Depth / 2 + 2000,
                            "deskchair" => primary.Depth / 2 + item.Depth / 2 + 100,
                            "bedside" => 0,
                            _ => 1700,
                        };
                        if (need.Role is "coffee" or "tv" or "deskchair")
                        {
                            if (frontDistance < 0)
                                continue;
                            score += Math.Abs(frontDistance - desired) * 3 + sideDistance * 5;
                            var wantedRotation =
                                need.Role == "tv" || need.Role == "deskchair"
                                    ? (primary.RotationDegrees + 180) % 360
                                    : primary.RotationDegrees;
                            score += AngleDistance(item.RotationDegrees, wantedRotation) * 12;
                        }
                        if (need.Role == "bedside")
                        {
                            var bedSide = primary.Width / 2 + item.Width / 2 + 80;
                            score +=
                                Math.Abs(sideDistance - bedSide) * 5
                                + Math.Abs(frontDistance + primary.Depth / 2 - item.Depth / 2) * 5;
                        }
                        if (need.Role == "seat")
                            score += Math.Abs(
                                Vector2.Distance(item.Position, primary.Position) - 2000
                            );
                    }
                    if (style == "Простор")
                        score += Vector2.Distance(item.Position, center) < 1100 ? 1800 : 0;
                    if (best is null || score < best.Score)
                        best = new(item.Position, rotation, score);
                }
            }
            if (best is null)
            {
                if (need.Required && anchor is null)
                    return new(
                        [],
                        needs.Count,
                        "Главный предмет не помещается с безопасными проходами. Попробуйте меньший подвид мебели или освободите комнату."
                    );
                continue;
            }
            item.Position = best.Position;
            item.RotationDegrees = best.Rotation;
            placed.Add(item);
            if (need.Required)
                anchor = item;
        }
        return new(
            placed,
            needs.Count,
            "Учтены стены, дверные зоны, проход к центру комнаты, окна и назначение мебели. Существующая мебель сохранена."
        );
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    private static float AngleDistance(float a, float b) =>
        Math.Min(Math.Abs(a - b), 360 - Math.Abs(a - b));

    public static Vector2 Forward(FurnitureItem f)
    {
        var a = f.RotationDegrees * MathF.PI / 180;
        return new(-MathF.Sin(a), MathF.Cos(a));
    }

    private static Vector2 Back(FurnitureItem f) => f.Position - Forward(f) * f.Depth / 2;

    private static Vector2[] Expanded(FurnitureItem f, float margin)
    {
        var w = f.Width / 2 + margin;
        var d = f.Depth / 2 + margin;
        var a = f.RotationDegrees * MathF.PI / 180;
        var c = MathF.Cos(a);
        var s = MathF.Sin(a);
        return new[]
        {
            new Vector2(-w, -d),
            new Vector2(w, -d),
            new Vector2(w, d),
            new Vector2(-w, d),
        }
            .Select(p => f.Position + new Vector2(p.X * c - p.Y * s, p.X * s + p.Y * c))
            .ToArray();
    }

    private static bool Fits(
        PlanDocument d,
        Room room,
        FurnitureItem item,
        IEnumerable<FurnitureItem> others,
        IReadOnlyList<Vector2[]> doors
    )
    {
        var corners = item.Corners;
        for (var i = 0; i < 4; i++)
        for (var t = 0; t <= 4; t++)
            if (
                !GeometryMath.ContainsPoint(
                    Vector2.Lerp(corners[i], corners[(i + 1) % 4], t / 4f),
                    room.Boundary
                )
            )
                return false;
        if (d.Walls.Any(w => GeometryMath.PolygonsIntersect(corners, WallPolygon(w))))
            return false;
        var clearance =
            item.CatalogId == "nightstand" ? 40
            : item.CatalogId == "chair-office" ? 60
            : 120;
        if (others.Any(f => GeometryMath.PolygonsIntersect(Expanded(item, clearance), f.Corners)))
            return false;
        if (doors.Any(zone => GeometryMath.PolygonsIntersect(corners, zone)))
            return false;
        return true;
    }

    public static Vector2[] WallPolygon(WallSegment w)
    {
        var n = new Vector2(-w.Direction.Y, w.Direction.X) * w.Thickness / 2;
        return [w.Start + n, w.End + n, w.End - n, w.Start - n];
    }

    private static bool NearOpening(FurnitureItem f, Opening o, WallSegment w, float distance) =>
        GeometryMath.DistanceToSegment(
            f.Position,
            w.Start + w.Direction * o.Offset,
            w.Start + w.Direction * (o.Offset + o.Width)
        )
        < distance + f.Depth / 2;

    public static IReadOnlyList<Vector2[]> DoorZones(PlanDocument d, Room room)
    {
        var zones = new List<Vector2[]>();
        var (min, max) = room.Bounds;
        var center = (min + max) / 2;
        foreach (var o in d.Openings.OfType<Door>())
        {
            var w = d.Walls.Find(w => w.Id == o.WallId);
            if (w is null)
                continue;
            var at = w.Start + w.Direction * (o.Offset + o.Width / 2);
            var n = new Vector2(-w.Direction.Y, w.Direction.X);
            if (!GeometryMath.ContainsPoint(at + n * 200, room.Boundary))
                n = -n;
            if (!GeometryMath.ContainsPoint(at + n * 200, room.Boundary))
                continue;
            var a = at - w.Direction * (o.Width / 2 + 100);
            var b = at + w.Direction * (o.Width / 2 + 100);
            zones.Add([a, b, b + n * 1000, a + n * 1000]);
            var target = center;
            if (!GeometryMath.ContainsPoint(target, room.Boundary))
                target =
                    room.Boundary.Aggregate(Vector2.Zero, (s, p) => s + p) / room.Boundary.Count;
            var start = at + n * 700;
            var direction = target - start;
            if (direction.Length() < 1)
                continue;
            var side = Vector2.Normalize(new(-direction.Y, direction.X)) * 350;
            zones.Add([start + side, target + side, target - side, start - side]);
        }
        return zones;
    }
}
