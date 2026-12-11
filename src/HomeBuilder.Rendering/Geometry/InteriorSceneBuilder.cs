using System.Numerics;
using HomeBuilder.Domain;

namespace HomeBuilder.Rendering;

public static class InteriorSceneBuilder
{
    public static IReadOnlyList<SceneFace> BuildBuilding(PlanDocument document, bool fullWalls)
    {
        var faces = new List<SceneFace>();
        float elevation = 0;
        for (var i = 0; i < document.Levels.Count; i++)
        {
            var level = document.LevelDocument(i);
            foreach (var face in Build(level, fullWalls))
                faces.Add(
                    face with
                    {
                        Points = face
                            .Points.Select(p => p + new Vector3(0, 0, elevation))
                            .ToArray(),
                    }
                );
            elevation +=
                Math.Max(
                    document.Levels[i].StoreyHeight,
                    document.Levels[i].Walls.Select(w => w.Height).DefaultIfEmpty(0).Max()
                ) + 450;
        }
        return faces;
    }

    public static IReadOnlyList<SceneFace> BuildWalk(PlanDocument document)
    {
        var faces = Build(document, true, true).ToList();
        foreach (var room in document.Rooms)
        {
            var height = document
                .Walls.Where(w =>
                    room.Boundary.Any(p => GeometryMath.DistanceToSegment(p, w.Start, w.End) < 1)
                )
                .Select(w => w.Height)
                .DefaultIfEmpty(2700)
                .Min();
            faces.Add(
                new(
                    room.Boundary.Select(p => new Vector3(p, height)).ToArray(),
                    "#F0EFE6",
                    .95f,
                    1,
                    -Vector3.UnitZ
                )
            );
        }
        return faces;
    }

    public static IReadOnlyList<SceneFace> Build(
        PlanDocument document,
        bool fullWalls,
        bool doorsOpen = false
    )
    {
        var faces = new List<SceneFace>();
        foreach (var room in document.Rooms)
        {
            var finish = document.FloorFor(room);
            Prism(faces, room.Boundary, -140, 0, finish.ColorHex);
            var (min, max) = room.Bounds;
            var spacing = finish.Pattern is FloorPattern.Tile or FloorPattern.Stone ? 600f : 220f;
            var tileWidth = finish.Pattern is FloorPattern.Planks or FloorPattern.Parquet
                ? 1100f
                : spacing;
            var coarsen = Math.Max(
                1,
                MathF.Sqrt((max.X - min.X) * (max.Y - min.Y) / (spacing * tileWidth * 1200))
            );
            spacing *= coarsen;
            tileWidth *= coarsen;
            for (var y = min.Y; y < max.Y && finish.Pattern != FloorPattern.Concrete; y += spacing)
            for (var x = min.X; x < max.X; x += tileWidth)
            {
                var width = tileWidth;
                var corners = new[]
                {
                    new Vector2(x + 3, y + 3),
                    new Vector2(x + width - 3, y + 3),
                    new Vector2(x + width - 3, y + spacing - 3),
                    new Vector2(x + 3, y + spacing - 3),
                };
                if (corners.All(p => GeometryMath.ContainsPoint(p, room.Boundary)))
                    faces.Add(
                        new(
                            corners.Select(p => new Vector3(p, 1)).ToArray(),
                            finish.ColorHex,
                            ((int)(x / width + y / spacing) % 3) * .035f + .91f,
                            0,
                            Vector3.UnitZ,
                            true
                        )
                    );
            }
        }
        foreach (var w in document.Walls)
        {
            var height = fullWalls ? w.Height : Math.Min(1050, w.Height);
            var openings = document
                .Openings.Where(o => o.WallId == w.Id)
                .OrderBy(o => o.Offset)
                .ToArray();
            float cursor = 0;
            void WallBox(float from, float to, float bottom, float top, string color = "#E0E4DD")
            {
                if (to - from < 1 || top - bottom < 1)
                    return;
                var n = new Vector2(-w.Direction.Y, w.Direction.X) * w.Thickness / 2;
                var a = w.Start + w.Direction * from;
                var b = w.Start + w.Direction * to;
                Prism(faces, [a + n, b + n, b - n, a - n], bottom, top, color);
            }
            foreach (var o in openings)
            {
                WallBox(cursor, o.Offset, 0, height);
                WallBox(o.Offset, o.Offset + o.Width, 0, Math.Min(o.SillHeight, height));
                WallBox(
                    o.Offset,
                    o.Offset + o.Width,
                    Math.Min(o.SillHeight + o.Height, height),
                    height
                );
                var top = Math.Min(o.SillHeight + o.Height, height);
                var bottom = o.SillHeight;
                if (top > bottom)
                {
                    var a = w.Start + w.Direction * o.Offset;
                    var b = a + w.Direction * o.Width;
                    var n = new Vector2(-w.Direction.Y, w.Direction.X) * 18;
                    var isPortal = o.StyleId == "arch";
                    if (!isPortal)
                    {
                        if (o is Window)
                            Prism(
                                faces,
                                [a + n, b + n, b - n, a - n],
                                bottom + 30,
                                top - 30,
                                "#B9DDE4"
                            );
                        if (o is Door && !doorsOpen)
                            Prism(
                                faces,
                                [a + n, b + n, b - n, a - n],
                                bottom + 20,
                                top - 20,
                                o.ColorHex
                            );
                        WallBox(
                            o.Offset,
                            o.Offset + 40,
                            bottom,
                            top,
                            o is Window ? "#F8FAF7" : "#B59D82"
                        );
                        WallBox(
                            o.Offset + o.Width - 40,
                            o.Offset + o.Width,
                            bottom,
                            top,
                            o is Window ? "#F8FAF7" : "#B59D82"
                        );
                        var parts =
                            o is Door && doorsOpen
                                ? 1
                                : o.StyleId switch
                                {
                                    "double-window" or "double-door" or "sliding" => 2,
                                    "triple" => 3,
                                    "panoramic" => 4,
                                    _ => 1,
                                };
                        for (var i = 1; i < parts; i++)
                            WallBox(
                                o.Offset + o.Width * i / parts - 15,
                                o.Offset + o.Width * i / parts + 15,
                                bottom,
                                top,
                                "#F3F5F0"
                            );
                        WallBox(
                            o.Offset,
                            o.Offset + o.Width,
                            Math.Max(bottom, top - 45),
                            top,
                            "#F3F5F0"
                        );
                    }
                }
                cursor = o.Offset + o.Width;
            }
            WallBox(cursor, w.Length, 0, height);
        }
        CloseWallJoints(faces, document, fullWalls);
        foreach (var item in document.Furniture)
            Furniture(faces, item);
        return faces;
    }

    private static void CloseWallJoints(
        List<SceneFace> faces,
        PlanDocument document,
        bool fullWalls
    )
    {
        var endpoints = document
            .Walls.SelectMany(w =>
                new[]
                {
                    (Wall: w, Start: true, Point: w.Start),
                    (Wall: w, Start: false, Point: w.End),
                }
            )
            .ToArray();
        for (var i = 0; i < endpoints.Length; i++)
        {
            var at = endpoints[i];
            var neighbours = Enumerable
                .Range(0, endpoints.Length)
                .Where(j => j != i && Vector2.DistanceSquared(at.Point, endpoints[j].Point) < .25f)
                .ToArray();
            if (neighbours.Length != 1 || neighbours[0] < i)
                continue;
            var other = endpoints[neighbours[0]];
            if (at.Wall.Id == other.Wall.Id)
                continue;
            var u = at.Wall.Direction * (at.Start ? 1 : -1);
            var v = other.Wall.Direction * (other.Start ? 1 : -1);
            static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
            var turn = Cross(u, v);
            if (Math.Abs(turn) < .0001f)
                continue;
            var side = turn > 0 ? -1f : 1f;
            var p = (at.Point + other.Point) / 2;
            var a = p + new Vector2(-u.Y, u.X) * at.Wall.Thickness / 2 * side;
            var b = p - new Vector2(-v.Y, v.X) * other.Wall.Thickness / 2 * side;
            var miter = a + u * (Cross(b - a, v) / turn);
            var limit = Math.Min(
                Math.Max(at.Wall.Thickness, other.Wall.Thickness) * 4,
                Math.Min(at.Wall.Length, other.Wall.Length) / 2
            );
            Vector2[] joint = Vector2.Distance(p, miter) <= limit ? [p, a, miter, b] : [p, a, b];
            IEnumerable<(float Bottom, float Top)> Solid(WallSegment wall, bool start)
            {
                var h = fullWalls ? wall.Height : Math.Min(1050, wall.Height);
                var opening = document.Openings.FirstOrDefault(o =>
                    o.WallId == wall.Id
                    && (start ? o.Offset < .5f : o.Offset + o.Width > wall.Length - .5f)
                );
                if (opening is null)
                {
                    yield return (0, h);
                    yield break;
                }
                yield return (0, Math.Min(h, opening.SillHeight));
                yield return (Math.Min(h, opening.SillHeight + opening.Height), h);
            }
            foreach (var left in Solid(at.Wall, at.Start))
            foreach (var right in Solid(other.Wall, other.Start))
                Prism(
                    faces,
                    joint,
                    Math.Max(left.Bottom, right.Bottom),
                    Math.Min(left.Top, right.Top),
                    "#E0E4DD"
                );
        }
    }

    public static void Furniture(List<SceneFace> faces, FurnitureItem f)
    {
        var w = f.Width;
        var d = f.Depth;
        var h = f.Height;
        Vector2 P(float x, float y)
        {
            var a = f.RotationDegrees * MathF.PI / 180;
            return f.Position
                + new Vector2(
                    x * MathF.Cos(a) - y * MathF.Sin(a),
                    x * MathF.Sin(a) + y * MathF.Cos(a)
                );
        }
        void Box(
            float x,
            float y,
            float width,
            float depth,
            float z,
            float height,
            string? color = null
        )
        {
            var radius = Math.Min(f.CornerRadius, Math.Min(width, depth) / 2);
            if (radius < 2)
            {
                Prism(
                    faces,
                    [
                        P(x - width / 2, y - depth / 2),
                        P(x + width / 2, y - depth / 2),
                        P(x + width / 2, y + depth / 2),
                        P(x - width / 2, y + depth / 2),
                    ],
                    z,
                    z + height,
                    color ?? f.ColorHex
                );
                return;
            }
            var points = new List<Vector2>(20);
            for (var corner = 0; corner < 4; corner++)
            {
                var c = corner switch
                {
                    0 => new Vector2(width / 2 - radius, depth / 2 - radius),
                    1 => new Vector2(-width / 2 + radius, depth / 2 - radius),
                    2 => new Vector2(-width / 2 + radius, -depth / 2 + radius),
                    _ => new Vector2(width / 2 - radius, -depth / 2 + radius),
                };
                for (var i = 0; i <= 4; i++)
                {
                    var a = (corner * 90 + i * 22.5f) * MathF.PI / 180;
                    var p = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius;
                    points.Add(P(p.X + x, p.Y + y));
                }
            }
            Prism(faces, points, z, z + height, color ?? f.ColorHex);
        }
        void Legs(float top)
        {
            foreach (var x in new[] { -w * .37f, w * .37f })
            foreach (var y in new[] { -d * .34f, d * .34f })
                Box(x, y, 55, 55, 0, top, "#635748");
        }
        switch (f.Category)
        {
            case FurnitureCategory.Decor:
                if (f.CatalogId.StartsWith("rug"))
                {
                    Prism(faces, f.Footprint, 2, h, f.ColorHex);
                    break;
                }
                if (f.CatalogId == "plant")
                {
                    Circle(faces, f.Position, w * .28f, 0, h * .32f, "#BBA38B");
                    Circle(faces, f.Position, w * .4f, h * .32f, h * .7f, f.ColorHex);
                    Circle(faces, f.Position, w * .25f, h * .7f, h, f.ColorHex);
                }
                else
                {
                    Circle(faces, f.Position, w * .4f, 0, 40, "#626864");
                    Box(0, 0, 35, 35, 40, h * .8f, "#626864");
                    Circle(faces, f.Position, w * .5f, h * .8f, h, f.ColorHex);
                }
                break;
            case FurnitureCategory.Appliances:
                Box(0, 0, w, d, 30, h - 30);
                if (f.CatalogId == "fridge")
                {
                    Box(0, d / 2 + 2, w - 50, 5, h * .3f, 6, "#63757A");
                    Box(w * .35f, d / 2 + 12, 18, 25, h * .5f, 180, "#53646A");
                }
                else
                {
                    Box(0, d / 2 + 3, w * .7f, 8, h * .2f, h * .5f, "#3F5057");
                    Box(0, d / 2 + 5, w * .5f, 10, h * .3f, h * .3f, "#A7B8BC");
                }
                break;
            case FurnitureCategory.Bathroom:
                if (f.CatalogId == "bathtub")
                {
                    Box(0, 0, w, d, 30, h - 30);
                    Box(0, 0, w - 130, d - 130, h - 30, 10, "#A9C6CC");
                }
                else if (f.CatalogId == "shower")
                {
                    Box(0, 0, w, d, 0, 100, "#E9EBE4");
                    Box(0, -d / 2 + 15, w, 30, 100, h - 100, "#AACBD2");
                    Box(-w / 2 + 15, 0, 30, d, 100, h - 100, "#AACBD2");
                }
                else if (f.CatalogId == "toilet")
                {
                    Box(0, -d * .3f, w, d * .3f, 0, h);
                    Box(0, d * .15f, w, d * .65f, 0, h * .55f);
                    Box(0, d * .15f, w * .65f, d * .42f, h * .55f, 10, "#A9C6CC");
                }
                else
                {
                    Box(0, 0, w, d, 60, h - 60);
                    Box(0, 0, w * .7f, d * .65f, h, 15, "#D3E4E5");
                }
                break;
            case FurnitureCategory.Sleeping:
                Box(0, 0, w, d, 80, 220);
                Box(0, 20, w - 65, d - 90, 300, 210, "#F1EEE5");
                Box(0, d * .16f, w - 90, d * .55f, 510, 30);
                Box(0, -d / 2 + 45, w, 90, 80, h - 80);
                Box(-w * .24f, -d * .29f, w * .4f, d * .2f, 510, 90, "#FAF8EF");
                if (w > 1300)
                    Box(w * .24f, -d * .29f, w * .4f, d * .2f, 510, 90, "#FAF8EF");
                break;
            case FurnitureCategory.Seating when f.CatalogId is not ("chair-office" or "pouf"):
                var seatDepth = f.CatalogId == "sofa-corner" ? Math.Min(d, 950) : d;
                var seatY = -(d - seatDepth) / 2;
                Legs(140);
                Box(0, seatY, w, seatDepth, 140, 210);
                Box(0, -d / 2 + 90, w, 180, 350, h - 350);
                Box(-w / 2 + 80, seatY, 160, seatDepth, 350, Math.Max(80, h * .65f - 350));
                Box(w / 2 - 80, seatY, 160, seatDepth, 350, Math.Max(80, h * .65f - 350));
                var seats =
                    w > 2000 ? 3
                    : w > 1200 ? 2
                    : 1;
                for (var i = 0; i < seats; i++)
                    Box(
                        -w / 2 + 180 + (w - 360) * (i + .5f) / seats,
                        seatY + 70,
                        (w - 360) / seats - 15,
                        seatDepth - 220,
                        350,
                        120
                    );
                if (f.CatalogId == "sofa-corner")
                    Box(w * .25f, d * .25f, w * .42f, d * .5f, 140, 330);
                break;
            case FurnitureCategory.Seating:
                if (f.CatalogId == "pouf")
                    Circle(faces, f.Position, w / 2, 0, h, f.ColorHex);
                else
                {
                    Box(0, 0, w * .8f, d * .8f, 430, 100);
                    Box(0, -d * .4f, w * .8f, 80, 500, h - 500);
                    Box(0, 0, 90, 90, 0, 430, "#535F6C");
                    Box(0, 0, w, 70, 20, 45, "#535F6C");
                }
                break;
            case FurnitureCategory.Work:
            case FurnitureCategory.Dining:
            case FurnitureCategory.Other:
                Legs(h - 60);
                if (f.CatalogId.Contains("round"))
                    Circle(faces, f.Position, w / 2, h - 60, h, f.ColorHex);
                else
                    Box(0, 0, w, d, h - 60, 60);
                if (f.Category == FurnitureCategory.Work)
                {
                    Box(0, -d * .19f, w * .4f, 45, h + 50, 300, "#465B61");
                    Box(0, -d * .19f, 80, 130, h, 70, "#718386");
                }
                break;
            case FurnitureCategory.Kitchen:
                Box(0, 0, w - 40, d - 40, 80, h - 130);
                Box(0, 0, w, d, h - 50, 50, "#E4E0D6");
                for (var i = 1; i < Math.Max(2, w / 600); i++)
                    Box(-w / 2 + i * 600, d / 2 - 14, 3, 10, 100, h - 200, "#8B9D92");
                if (f.CatalogId.StartsWith("kitchen"))
                {
                    Box(-w * .27f, 0, w * .22f, d * .6f, h, 8, "#A6B7BA");
                    Box(w * .26f, 0, w * .24f, d * .65f, h, 8, "#39474B");
                }
                break;
            default:
                Box(0, 0, w, d, 40, h - 40);
                if (f.CatalogId == "shelf")
                    for (var z = 350; z < h; z += 350)
                        Box(0, 0, w - 70, d + 3, z, 35, "#E6D5B7");
                else
                {
                    Box(0, d / 2 + 1, 4, 3, 80, h - 130, "#718477");
                    Box(-45, d / 2 + 10, 12, 15, h * .5f, 100, "#676E68");
                    Box(45, d / 2 + 10, 12, 15, h * .5f, 100, "#676E68");
                }
                break;
        }
    }

    public static void Prism(
        List<SceneFace> faces,
        IReadOnlyList<Vector2> polygon,
        float bottom,
        float top,
        string color
    )
    {
        if (top <= bottom)
            return;
        faces.Add(
            new(
                polygon.Select(p => new Vector3(p, bottom)).Reverse().ToArray(),
                color,
                .7f,
                1,
                -Vector3.UnitZ
            )
        );
        faces.Add(
            new(polygon.Select(p => new Vector3(p, top)).ToArray(), color, 1.05f, 1, Vector3.UnitZ)
        );
        var clockwise = Room.SignedArea(polygon) < 0;
        for (var i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            if (Vector2.DistanceSquared(a, b) < .001f)
                continue;
            var n = Vector2.Normalize(new(b.Y - a.Y, a.X - b.X)) * (clockwise ? -1 : 1);
            var light = .8f + Vector2.Dot(n, Vector2.Normalize(new(-1, -2))) * .15f;
            faces.Add(
                new(
                    [new(a, bottom), new(b, bottom), new(b, top), new(a, top)],
                    color,
                    light,
                    1,
                    new Vector3(n, 0)
                )
            );
        }
    }

    private static void Circle(
        List<SceneFace> faces,
        Vector2 at,
        float radius,
        float bottom,
        float top,
        string color
    )
    {
        var p = Enumerable
            .Range(0, 24)
            .Select(i =>
                at
                + new Vector2(MathF.Cos(i * MathF.Tau / 24), MathF.Sin(i * MathF.Tau / 24)) * radius
            )
            .ToArray();
        Prism(faces, p, bottom, top, color);
    }
}
