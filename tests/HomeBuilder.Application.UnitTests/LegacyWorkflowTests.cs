using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using HomeBuilder.Application;
using HomeBuilder.Domain;
using HomeBuilder.Infrastructure.Catalog;
using HomeBuilder.Infrastructure.Persistence;
using HomeBuilder.Infrastructure.Recovery;
using HomeBuilder.Presentation.ViewModels;
using HomeBuilder.Rendering;

namespace HomeBuilder.Application.UnitTests;

public class LegacyWorkflowTests
{
    [Fact]
    public void FullWorkflow()
    {
        var planFiles = new JsonPlanRepository();
        var catalog = new EmbeddedInteriorCatalog();

        var count = 0;
        void Check(bool condition, string name)
        {
            if (!condition)
            {
                Console.Error.WriteLine($"FAIL: {name}");
                throw new Exception($"FAIL: {name}");
            }
            Console.WriteLine($"PASS {++count}: {name}");
        }
        PlanDocument Rectangle()
        {
            var d = new PlanDocument();
            Vector2[] p = [new(0, 0), new(6000, 0), new(6000, 4000), new(0, 4000)];
            for (var i = 0; i < 4; i++)
                d.Walls.Add(new(Guid.NewGuid(), p[i], p[(i + 1) % 4]));
            d.RefreshRooms();
            return d;
        }
        var d = Rectangle();
        Check(
            d.Rooms.Count == 1 && Math.Abs(d.Rooms[0].AreaSquareMeters - 24) < .01,
            "closed room area"
        );
        d.Walls.Add(new(Guid.NewGuid(), new(3000, 0), new(3000, 4000)));
        d.RefreshRooms();
        Check(
            d.Rooms.Count == 2 && Math.Abs(d.Rooms.Sum(r => r.AreaSquareMeters) - 24) < .01,
            "partition with T junctions"
        );
        d.Walls.Add(new(Guid.NewGuid(), new(0, 2000), new(6000, 2000)));
        d.RefreshRooms();
        Check(d.Rooms.Count == 4, "crossing partitions");
        d = Rectangle();
        d.Walls.Add(new(Guid.NewGuid(), new(6000, 4000), new(8000, 4000)));
        d.RefreshRooms();
        Check(d.Rooms.Count == 1, "room survives dangling wall");
        d = Rectangle();
        d.Walls.RemoveAt(0);
        d.RefreshRooms();
        Check(d.Rooms.Count == 0, "open contour is not a room");
        var vm = new MainViewModel(
            planFiles,
            planFiles,
            planFiles,
            new FilePlanRecoveryStore(),
            catalog
        );
        Check(
            vm.Document.Rooms.Count == 1 && vm.Document.Furniture.Count == 3 && !vm.IsDirty,
            "demo initialization"
        );
        var json = planFiles.Serialize(vm.Document);
        Check(
            planFiles.Serialize(planFiles.Deserialize(json)) == json,
            "file round trip preserves geometry and ids"
        );
        Check(
            XDocument.Parse(planFiles.ExportSvg(vm.Document)).Root!.Name.LocalName == "svg",
            "SVG is valid XML"
        );
        vm.NewBlank();
        vm.AddWall(new(0, 0), new(4000, 0));
        Check(vm.Document.Walls.Count == 1 && vm.IsDirty, "add wall marks document dirty");
        vm.Editor.UndoCommand.Execute(null);
        Check(vm.Document.Walls.Count == 0 && !vm.IsDirty, "undo restores clean state");
        vm.Editor.RedoCommand.Execute(null);
        Check(vm.Document.Walls.Count == 1, "redo wall");
        vm.Editor.SelectedFurniture = "Кровать";
        var f = vm.PlaceFurniture(new(2000, 2000));
        vm.RotateSelectionCommand.Execute(null);
        Check(f.RotationDegrees == 90, "rotate selected item");
        vm.Editor.UndoCommand.Execute(null);
        Check(vm.Document.Furniture[0].RotationDegrees == 0, "undo rotation");
        vm.EditName = "Моя кровать";
        vm.EditWidth = 1600;
        vm.EditDepth = 1900;
        vm.ApplyPropertiesCommand.Execute(null);
        Check(
            vm.Document.Furniture[0].Name == "Моя кровать"
                && vm.Document.Furniture[0].Width == 1600,
            "apply furniture properties"
        );
        vm.DuplicateSelectionCommand.Execute(null);
        Check(
            vm.Document.Furniture.Count == 2
                && vm.Document.Furniture.Select(f => f.Id).Distinct().Count() == 2,
            "duplicate uses new id"
        );
        vm.DeleteSelectionCommand.Execute(null);
        Check(vm.Document.Furniture.Count == 1, "delete selection");
        vm.Editor.UndoCommand.Execute(null);
        Check(vm.Document.Furniture.Count == 2, "undo deletion");
        vm.NewDemo();
        var wall = vm.Document.Walls[0];
        vm.AddOpening(wall, new(1000, 0), true);
        var openings = vm.Document.Openings.Count;
        vm.AddOpening(wall, new(1000, 0), true);
        Check(vm.Document.Openings.Count == openings, "overlapping opening rejected");
        vm.Select(wall.Id);
        vm.DeleteSelectionCommand.Execute(null);
        Check(
            vm.Document.Openings.All(o => o.WallId != wall.Id),
            "deleting wall removes its openings"
        );
        vm.Editor.UndoCommand.Execute(null);
        Check(vm.Document.Openings.Count == openings, "undo restores wall and openings together");
        vm.NewDemo();
        var before = planFiles.Serialize(vm.Document);
        vm.GenerateLayoutsCommand.Execute(null);
        Check(
            vm.Document.Furniture.All(f => !vm.IsColliding(f)),
            "auto layout has no furniture-wall or furniture-furniture collisions"
        );
        if (vm.Editor.CanUndo)
        {
            vm.Editor.UndoCommand.Execute(null);
            Check(
                planFiles.Serialize(vm.Document) == before,
                "auto layout undone as single action"
            );
        }
        foreach (
            var bad in new[]
            {
                "{}",
                json.Replace("\"Version\": 4", "\"Version\": 999"),
                json.Replace("\"Thickness\": 120", "\"Thickness\": -1"),
            }
        )
        {
            var rejected = false;
            try
            {
                planFiles.Deserialize(bad);
            }
            catch (Exception e) when (e is InvalidDataException or JsonException)
            {
                rejected = true;
            }
            Check(rejected, "invalid plan rejected");
        }
        var temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".homebuilder.json");
        try
        {
            planFiles.SaveAtomic(temp, json);
            Check(File.ReadAllText(temp) == json, "atomic file write");
        }
        finally
        {
            File.Delete(temp);
        }

        // Interior customization is part of the document and history, including old v1 files.
        vm.NewDemo();
        vm.Select(vm.Document.Furniture[0].Id);
        vm.EditColor = catalog.Colors[2];
        vm.ApplyPropertiesCommand.Execute(null);
        Check(
            vm.Document.Furniture[0].ColorHex == catalog.Colors[2].Hex,
            "furniture upholstery color"
        );
        vm.DuplicateSelectionCommand.Execute(null);
        Check(
            vm.Document.Furniture[^1].ColorHex == catalog.Colors[2].Hex
                && vm.Document.Furniture[^1].CatalogId == "sofa-3",
            "duplicate preserves subtype and color"
        );
        vm.SelectedFloor = catalog.Floors[4];
        Check(
            vm.Document.FloorFor(vm.Document.Rooms[0]).Pattern == FloorPattern.Tile,
            "floor material applies to selected room"
        );
        var custom = planFiles.Serialize(vm.Document);
        var loaded = planFiles.Deserialize(custom);
        Check(
            loaded.FloorFor(loaded.Rooms[0]).Pattern == FloorPattern.Tile
                && loaded.Furniture[0].ColorHex == catalog.Colors[2].Hex,
            "materials survive file round trip"
        );
        vm.Editor.UndoCommand.Execute(null);
        Check(
            vm.Document.FloorFor(vm.Document.Rooms[0]).Pattern == FloorPattern.Planks,
            "undo floor material"
        );
        var oldJson =
            """{"Version":1,"Walls":[],"Openings":[],"Furniture":[{"Id":"873de7e6-4b18-49bd-b09a-d4439b482140","Name":"Диван","Width":1800,"Depth":900,"Height":800,"Category":0,"Position":{"X":1200,"Y":1000},"Rotation":0}]}""";
        Check(
            planFiles.Deserialize(oldJson).Furniture[0].ColorHex == "#82A899",
            "v1 file migration supplies defaults"
        );
        var badColor = custom.Replace(catalog.Colors[2].Hex, "red<script>");
        var colorRejected = false;
        try
        {
            planFiles.Deserialize(badColor);
        }
        catch (InvalidDataException)
        {
            colorRejected = true;
        }
        Check(colorRejected, "invalid material colors rejected");
        vm.NewBlank();
        vm.Editor.SelectedFurniture = "Диван";
        vm.Editor.SelectedFurnitureModel = catalog.Model("sofa-corner");
        var corner = vm.PlaceFurniture(new(2000, 2000));
        Check(
            corner.CatalogId == "sofa-corner" && corner.Depth == 1700,
            "corner sofa subtype dimensions"
        );
        vm.NewDemo();
        vm.Editor.SelectedDoorModel = catalog.Doors[2];
        vm.AddOpening(vm.Document.Walls[1], new(6000, 1800), true);
        Check(
            vm.Document.Openings[^1].StyleId == "sliding" && vm.Document.Openings[^1].Width == 1600,
            "sliding door preset"
        );
        vm.Editor.SelectedWindowModel = catalog.Windows[3];
        vm.AddOpening(vm.Document.Walls[3], new(0, 2100), false);
        Check(
            vm.Document.Openings[^1].StyleId == "panoramic"
                && vm.Document.Openings[^1].SillHeight == 100,
            "panoramic window preset"
        );
        vm.Select(vm.Document.Openings[^1].Id);
        vm.EditOpeningModel = catalog.Windows[0];
        vm.EditOpeningWidth = 900;
        vm.ApplyOpeningPropertiesCommand.Execute(null);
        Check(
            vm.Document.Openings[^1].StyleId == "single" && vm.Document.Openings[^1].Width == 900,
            "opening inspector edits model and dimensions"
        );
        var scene = InteriorSceneBuilder.Build(vm.Document, true);
        Check(
            scene.Count > 100
                && scene.All(f =>
                    f.Points.Count >= 3
                    && f.Points.All(p =>
                        float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z)
                    )
                ),
            "3D scene contains finite floor wall and furniture geometry"
        );
        Check(
            scene.Any(f => f.Points.Any(p => p.Z >= 2700))
                && scene.Any(f => f.Color == vm.Document.Furniture[0].ColorHex),
            "3D scene preserves wall height and upholstery"
        );
        Check(InteriorSceneBuilder.Build(vm.Document, false).Count > 0, "3D cutaway scene");
        foreach (var kind in Enum.GetValues<RoomType>())
        {
            d = Rectangle();
            d.Openings.Add(new Door(Guid.NewGuid(), d.Walls[2].Id, 2400));
            d.Openings.Add(new Window(Guid.NewGuid(), d.Walls[0].Id, 1800));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var result = SmartLayout.Generate(d, d.Rooms[0], kind, "Простор", catalog);
            watch.Stop();
            Console.WriteLine(
                $"Layout {kind}: {result.Items.Count} items, {watch.ElapsedMilliseconds} ms"
            );
            Check(result.Items.Count >= 2, $"{kind}: functional group fits");
            Check(
                result.Items.All(f =>
                    f.Corners.All(p => GeometryMath.ContainsPoint(p, d.Rooms[0].Boundary))
                ),
                $"{kind}: furniture inside room"
            );
            Check(
                result.Items.All(f =>
                    d.Walls.All(w =>
                        !GeometryMath.PolygonsIntersect(f.Corners, SmartLayout.WallPolygon(w))
                    )
                ),
                $"{kind}: no wall collisions"
            );
            Check(
                result.Items.All(f =>
                    result.Items.All(other =>
                        other.Id == f.Id
                        || !GeometryMath.PolygonsIntersect(f.Corners, other.Corners)
                    )
                ),
                $"{kind}: no furniture collisions"
            );
            Check(
                result.Items.All(f =>
                    SmartLayout
                        .DoorZones(d, d.Rooms[0])
                        .All(zone => !GeometryMath.PolygonsIntersect(f.Corners, zone))
                ),
                $"{kind}: door zones and entry routes free"
            );
            if (kind == RoomType.Office)
            {
                var desk = result.Items.First(f => f.Category == FurnitureCategory.Work);
                var chair = result.Items.First(f => f.CatalogId == "chair-office");
                Check(
                    Vector2.Dot(chair.Position - desk.Position, SmartLayout.Forward(desk)) > 0,
                    "office chair faces desk from working side"
                );
            }
            if (kind == RoomType.Bedroom)
                Check(
                    result.Items[0].Category == FurnitureCategory.Sleeping,
                    "bedroom starts with bed"
                );
        }

        // L shaped geometry must never place furniture across the reentrant corner.
        d = new();
        Vector2[] concave =
        [
            new(0, 0),
            new(6000, 0),
            new(6000, 2000),
            new(3000, 2000),
            new(3000, 5000),
            new(0, 5000),
        ];
        for (var i = 0; i < concave.Length; i++)
            d.Walls.Add(new(Guid.NewGuid(), concave[i], concave[(i + 1) % concave.Length]));
        d.RefreshRooms();
        var concaveResult = SmartLayout.Generate(
            d,
            d.Rooms[0],
            RoomType.LivingRoom,
            "Хранение",
            catalog
        );
        Check(
            concaveResult.Items.All(f =>
                f.Corners.All(p => GeometryMath.ContainsPoint(p, concave))
            ),
            "layout handles concave rooms"
        );

        // Tangent fillets preserve topology, openings, materials and a single undo step.
        d = Rectangle();
        var edit = CornerRounding.Prepare(d, d.Walls[0].Id, true, 400, out var reason);
        Check(edit is not null, "wall corner fillet accepted");
        var rounded = new PlanDocument();
        rounded.Walls.AddRange(edit!.Walls);
        rounded.RefreshRooms();
        Check(rounded.Rooms.Count == 1 && rounded.Walls.Count > 4, "fillet keeps room closed");
        Check(
            Math.Abs(rounded.Rooms[0].AreaSquareMeters - (24 - (1 - Math.PI / 4) * .16)) < .003,
            "fillet room area matches circular corner"
        );
        Check(rounded.Walls.All(w => w.Length >= 1), "fillet has no zero length segments");
        d.Openings.Add(new Door(Guid.NewGuid(), d.Walls[0].Id, 5000, 900));
        var blocked = CornerRounding.Prepare(d, d.Walls[0].Id, true, 400, out reason);
        Check(
            blocked is null && d.Walls.Count == 4,
            "fillet refuses to cut through opening atomically"
        );
        Check(
            CornerRounding.Prepare(d, d.Walls[0].Id, true, 5000, out reason) is null,
            "oversized corner radius rejected"
        );
        var reverse = Rectangle();
        reverse.Walls[0] = reverse.Walls[0] with { Start = new(6000, 0), End = new(0, 0) };
        var reverseEdit = CornerRounding.Prepare(
            reverse,
            reverse.Walls[0].Id,
            false,
            500,
            out reason
        );
        Check(reverseEdit is not null, "fillet supports reversed wall directions");
        vm.NewDemo();
        var original = planFiles.Serialize(vm.Document);
        vm.Select(vm.Document.Walls[0].Id);
        vm.CornerRadius = 400;
        vm.RoundAtEnd = true;
        vm.RoundCornerCommand.Execute(null);
        Check(
            vm.Document.Rooms.Count == 1 && vm.Document.Walls.Count > 4,
            "round corner through editor command"
        );
        Check(
            vm.Document.FloorFor(vm.Document.Rooms[0]).Name == catalog.Floors[0].Name,
            "rounding preserves floor finish"
        );
        vm.Editor.UndoCommand.Execute(null);
        Check(planFiles.Serialize(vm.Document) == original, "fillet undone as one operation");
        vm.Editor.RedoCommand.Execute(null);
        Check(vm.Document.Walls.Count > 4, "redo fillet");
        vm.NewDemo();
        vm.Select(vm.Document.Furniture[1].Id);
        vm.EditCornerRadius = 200;
        vm.ApplyPropertiesCommand.Execute(null);
        var soft = vm.Document.Furniture[1];
        Check(
            soft.CornerRadius == 200 && soft.Footprint.Count > 4,
            "furniture corner radius produces rounded footprint"
        );
        var softFile = planFiles.Deserialize(planFiles.Serialize(vm.Document));
        Check(softFile.Furniture[1].CornerRadius == 200, "rounded furniture saved and restored");
        Check(
            !GeometryMath.ContainsPoint(soft.Corners[0], soft.Footprint),
            "rounded corners excluded from hit footprint"
        );
        vm.Editor.CatalogQuery = "ванна";
        Check(
            vm.Editor.CatalogResults.Length == 1 && vm.Editor.CatalogResults[0].Id == "bathtub",
            "catalog search filters models"
        );
        vm.Editor.CatalogQuery = "";
        vm.Editor.CatalogFamily = "Декор";
        Check(vm.Editor.CatalogResults.Length == 4, "catalog category filters models");
        Check(
            catalog.Furniture.Count == 50
                && catalog.Furniture.Select(m => m.Id).Distinct().Count() == 50,
            "catalog contains 50 unique models"
        );
        foreach (var model in catalog.Furniture)
        {
            var modelScene = new List<SceneFace>();
            InteriorSceneBuilder.Furniture(modelScene, model.Create(new(2000, 2000)));
            Check(
                modelScene.Count > 0
                    && modelScene.All(face =>
                        face.Points.All(p =>
                            float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z)
                        )
                    ),
                $"3D model {model.Id} is finite"
            );
        }
        vm.NewDemo();
        vm.Editor.SelectedFurnitureModel = catalog.Model("rug");
        var rug = vm.PlaceFurniture(vm.Document.Furniture[0].Position);
        Check(
            !vm.IsColliding(rug) && !vm.IsColliding(vm.Document.Furniture[0]),
            "rugs do not collide with furniture"
        );
        var testScene = InteriorSceneBuilder.Build(vm.Document, true);
        var projection = new SceneProjection(testScene);
        projection.Update(-.65f, .78f, 1200, 700, 8000, Vector2.Zero, false);
        var detailedCount = projection.VisibleCount;
        Check(
            detailedCount > 0 && detailedCount < testScene.Count,
            "3D backface culling reduces submitted faces"
        );
        projection.Update(-.65f, .78f, 1200, 700, 8000, Vector2.Zero, true);
        Check(projection.VisibleCount < detailedCount, "adaptive interaction removes floor detail");
        Check(
            projection
                .Visible.Take(projection.VisibleCount)
                .All(face => face.Screen.All(p => float.IsFinite(p.X) && float.IsFinite(p.Y))),
            "projected vertices are finite"
        );
        for (var i = 0; i < 30; i++)
            projection.Update(i * .03f, .78f, 1200, 700, 8000, Vector2.Zero, true);
        var allocationStart = GC.GetAllocatedBytesForCurrentThread();
        var benchmark = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 300; i++)
            projection.Update(i * .03f, .78f, 1200, 700, 8000, Vector2.Zero, true);
        benchmark.Stop();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - allocationStart;
        Console.WriteLine(
            $"PERF cached projection: {benchmark.Elapsed.TotalMilliseconds / 300:F3} ms/frame, {allocated / 300} bytes/frame; {testScene.Count} faces"
        );
        Check(
            allocated < 100_000,
            "camera projection reuses buffers instead of per-face allocations"
        );
        var references = projection.Faces.Select(face => face.Screen).ToArray();
        projection.Update(1.2f, 1.2f, 1600, 900, 6500, new(10, 10), false);
        Check(
            projection
                .Faces.Select((face, index) => ReferenceEquals(face.Screen, references[index]))
                .All(x => x),
            "camera preserves vertex buffers on resize and rotation"
        );

        // Visibility must be independent of face order, including intersecting opaque surfaces.
        SceneFace[] overlap =
        [
            new([new(0, 0, 0), new(1000, 0, 0), new(1000, 1000, 0), new(0, 1000, 0)], "#FF0000"),
            new(
                [new(200, 200, 500), new(800, 200, 500), new(800, 800, 500), new(200, 800, 500)],
                "#00FF00"
            ),
        ];
        var frontProjection = new SceneProjection(overlap);
        frontProjection.Update(0, 1.55f, 256, 256, 1600, Vector2.Zero, false);
        var rasterA = new DepthRasterizer(256, 256);
        rasterA.Render(frontProjection);
        var reverseProjection = new SceneProjection(overlap.Reverse().ToArray());
        reverseProjection.Update(0, 1.55f, 256, 256, 1600, Vector2.Zero, false);
        var rasterB = new DepthRasterizer(256, 256);
        rasterB.Render(reverseProjection);
        Check(
            rasterA.Pixels.SequenceEqual(rasterB.Pixels),
            "depth rasterizer is independent of face order"
        );
        Check(
            rasterA.Pixels.Any(p => p == unchecked((int)0xFF00FF00))
                && rasterA.Pixels.Any(p => p == unchecked((int)0xFFFF0000)),
            "front and exposed back faces both render"
        );
        var convex = new[]
        {
            new Vector3(-500, -500, 0),
            new Vector3(500, -500, 0),
            new Vector3(500, 500, 0),
            new Vector3(-500, 500, 0),
        };
        var squareScene = new SceneProjection([new(convex, "#FFFFFF")]);
        squareScene.Update(0, MathF.PI / 2, 200, 200, 1000, Vector2.Zero, false);
        var solidRaster = new DepthRasterizer(200, 200);
        solidRaster.Render(squareScene);
        Check(
            Enumerable
                .Range(15, 170)
                .All(y =>
                    Enumerable
                        .Range(5, 190)
                        .All(x => solidRaster.Pixels[y * 200 + x] != unchecked((int)0xFF17242A))
                ),
            "shared triangle edges have no background cracks"
        );
        Vector3[] lShape =
        [
            new(0, 0, 0),
            new(6000, 0, 0),
            new(6000, 2000, 0),
            new(3000, 2000, 0),
            new(3000, 5000, 0),
            new(0, 5000, 0),
        ];
        var lTriangles = MeshTriangulation.Triangulate(lShape);
        double triangleArea = 0;
        for (var i = 0; i < lTriangles.Length; i += 3)
            triangleArea +=
                Vector3
                    .Cross(
                        lShape[lTriangles[i + 1]] - lShape[lTriangles[i]],
                        lShape[lTriangles[i + 2]] - lShape[lTriangles[i]]
                    )
                    .Length() / 2;
        Check(
            Math.Abs(triangleArea - 21_000_000) < 1,
            "concave floor triangulation preserves area without filling cutout"
        );
        vm.NewDemo();
        var firstLevel = vm.Document.ActiveLevel.Id;
        var firstCount = vm.Document.Furniture.Count;
        vm.DuplicateLevelCommand.Execute(null);
        Check(
            vm.Document.Levels.Count == 2
                && vm.Document.ActiveLevelIndex == 1
                && vm.Document.Furniture.Count == firstCount,
            "duplicate level copies complete content"
        );
        Check(
            vm.Document.Levels.SelectMany(l => l.Walls.Select(w => w.Id)).Distinct().Count() == 8,
            "duplicated level has independent wall identities"
        );
        Check(
            vm.Document.Levels[1]
                .Openings.All(o => vm.Document.Levels[1].Walls.Any(w => w.Id == o.WallId)),
            "copied openings reference copied walls"
        );
        vm.Select(vm.Document.Furniture[0].Id);
        vm.EditName = "Только второй этаж";
        vm.ApplyPropertiesCommand.Execute(null);
        Check(
            vm.Document.Levels[0].Furniture[0].Name != "Только второй этаж",
            "level furniture edits remain isolated"
        );
        vm.LevelNameDraft = "Мансарда";
        vm.RenameLevelCommand.Execute(null);
        var buildingJson = planFiles.Serialize(vm.Document);
        var building = planFiles.Deserialize(buildingJson);
        Check(
            building.Levels.Count == 2
                && building.Levels[1].Name == "Мансарда"
                && building.ActiveLevelIndex == 1,
            "multiple levels and active view round trip"
        );
        vm.MarkSaved("building.homebuilder.json");
        vm.SelectedLevelIndex = 0;
        Check(!vm.IsDirty, "switching floors does not mark saved content dirty");
        vm.AddLevelCommand.Execute(null);
        Check(
            vm.Document.Levels.Count == 3 && vm.Document.Walls.Count == 0,
            "add blank third level"
        );
        vm.Editor.UndoCommand.Execute(null);
        Check(
            vm.Document.Levels.Count == 2 && vm.Document.ActiveLevel.Id == firstLevel,
            "undo added level restores previous selection"
        );
        vm.SelectedLevelIndex = 1;
        vm.RemoveLevelCommand.Execute(null);
        Check(vm.Document.Levels.Count == 1, "remove active level");
        vm.Editor.UndoCommand.Execute(null);
        Check(
            vm.Document.Levels.Count == 2 && vm.Document.ActiveLevel.Name == "Мансарда",
            "undo deletion restores entire level"
        );
        var buildingScene = InteriorSceneBuilder.BuildBuilding(vm.Document, true);
        Check(
            buildingScene.Max(f => f.Points.Max(p => p.Z)) > 5000,
            "3D building scene separates floors by elevation"
        );
        var sceneCopy = planFiles.Deserialize(buildingJson);
        sceneCopy.Levels[0].Name = "Изменено";
        Check(
            vm.Document.Levels[0].Name != "Изменено",
            "loaded building is independent from original"
        );
        var malformed = buildingJson.Replace("\"StoreyHeight\": 3000", "\"StoreyHeight\": -10");
        var floorRejected = false;
        try
        {
            planFiles.Deserialize(malformed);
        }
        catch (InvalidDataException)
        {
            floorRejected = true;
        }
        Check(floorRejected, "invalid floor height rejected");
        Check(
            catalog.Furniture.All(model =>
            {
                var mesh = new List<SceneFace>();
                InteriorSceneBuilder.Furniture(mesh, model.Create(Vector2.Zero));
                return mesh.All(face => MeshTriangulation.Triangulate(face.Points).Length >= 3);
            }),
            "every furniture face triangulates into a complete surface"
        );
        var rasterPerf = new DepthRasterizer(800, 500);
        var depthWatch = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 60; i++)
        {
            projection.Update(i * .02f, .78f, 800, 500, 8000, Vector2.Zero, true);
            rasterPerf.Render(projection);
        }
        depthWatch.Stop();
        Console.WriteLine(
            $"PERF depth projection and raster at 800x500: {depthWatch.Elapsed.TotalMilliseconds / 60:F2} ms/frame"
        );

        // Regression coverage for rounded junctions, floor slabs and imported coordinates.
        var jointPlan = Rectangle();
        var jointScene = InteriorSceneBuilder.Build(jointPlan, true);
        Check(
            jointScene.Any(face =>
                face.Normal == Vector3.UnitZ
                && face.Points.All(p => p.Z == 2700)
                && GeometryMath.ContainsPoint(
                    new(-40, -40),
                    face.Points.Select(p => new Vector2(p.X, p.Y)).ToArray()
                )
            ),
            "outside wall corners have solid joined surfaces"
        );
        Check(
            jointScene.Any(face =>
                face.Normal == -Vector3.UnitZ && face.Points.All(p => p.Z == -140)
            ),
            "floor slab has a closed underside"
        );
        Check(
            InteriorSceneBuilder
                .Build(rounded, true)
                .All(face => MeshTriangulation.Triangulate(face.Points).Length >= 3),
            "every rounded wall joint has a valid closed mesh"
        );
        var translatedTriangles = MeshTriangulation.Triangulate(
            lShape.Select(p => p + new Vector3(900000, -900000, 30000)).ToArray()
        );
        Check(
            lTriangles.SequenceEqual(translatedTriangles),
            "triangulation is stable for distant imported coordinates"
        );
        var recoveryDirectory = Path.Combine(Path.GetTempPath(), "homebuilder-check-" + Guid.NewGuid());
        var recoveryStore = new FilePlanRecoveryStore(recoveryDirectory);
        try
        {
            recoveryStore.Write(buildingJson);
            Check(
                planFiles.Deserialize(File.ReadAllText(recoveryStore.FilePath)).Levels.Count == 2,
                "recovery snapshot restores the entire building"
            );
            recoveryStore.Write(json);
            Check(
                File.ReadAllText(recoveryStore.FilePath) == json
                    && Directory.GetFiles(recoveryDirectory).Length == 1,
                "recovery updates atomically without leftover temporary files"
            );
        }
        finally
        {
            File.Delete(recoveryStore.FilePath);
            Directory.Delete(recoveryDirectory);
        }
        vm.NewDemo();
        vm.DuplicateLevelCommand.Execute(null);
        vm.LevelHeightDraft = 3600;
        vm.RenameLevelCommand.Execute(null);
        Check(vm.Document.ActiveLevel.StoreyHeight == 3600, "floor height can be edited");
        vm.Editor.UndoCommand.Execute(null);
        Check(vm.Document.ActiveLevel.StoreyHeight == 3000, "floor height edits are undoable");
        var floorList = vm.LevelNames;
        vm.SelectedLevelIndex = 0;
        vm.Select(vm.Document.Furniture[0].Id);
        vm.RotateSelectionCommand.Execute(null);
        Check(
            ReferenceEquals(floorList, vm.LevelNames)
                && vm.SelectedLevelIndex == 0
                && vm.Document.ActiveLevelIndex == 0,
            "ordinary editing preserves the stable floor selector"
        );
        vm.SelectedLevelIndex = 1;
        var fitEvents = 0;
        vm.FitRequested += () => fitEvents++;
        vm.Editor.UndoCommand.Execute(null);
        Check(
            vm.Document.ActiveLevelIndex == 0 && fitEvents == 1,
            "undo across floors switches and fits the restored floor"
        );

        // First-person navigation, obstacle avoidance and perspective near-plane clipping.
        vm.NewDemo();
        var walk = new WalkNavigation(vm.Document);
        Check(
            walk.EnterRoom(0) && walk.CanStand(walk.Position),
            "walk starts in a free position inside the room"
        );
        Check(
            walk.Eye.Z == 1600 && !walk.CanStand(new(-1000, -1000)),
            "walk camera uses eye height and stays inside the level"
        );
        Check(
            !walk.CanStand(vm.Document.Furniture[0].Position) && !walk.CanStand(new(3000, 80)),
            "walk blocks furniture and wall clearance"
        );
        var walkBefore = walk.Position;
        walk.Move(1, 1, .1f);
        Check(
            Vector2.Distance(walkBefore, walk.Position) <= 151,
            "diagonal movement has the same speed as straight movement"
        );
        Check(walk.Teleport(new(4000, 1000)), "walk can reset to a free test location");
        walk.Look(MathF.PI - walk.Yaw, 0);
        for (var i = 0; i < 100; i++)
            walk.Move(1, 0, .1f, true);
        Check(
            walk.Position.Y >= 239 && walk.Position.Y < 300,
            "walk cannot tunnel through a wall at high speed"
        );
        walk.Look(0, 100);
        Check(walk.Pitch <= 1.3f, "walk look pitch is constrained");
        var partition = Rectangle();
        partition.Walls.Add(new(Guid.NewGuid(), new(3000, 0), new(3000, 4000)));
        partition.Openings.Add(new Door(Guid.NewGuid(), partition.Walls[^1].Id, 1500, 1000));
        partition.RefreshRooms();
        var doorWalk = new WalkNavigation(partition);
        Check(doorWalk.Teleport(new(2500, 2000)), "walk can start beside an internal door");
        doorWalk.Look(MathF.PI / 2 - doorWalk.Yaw, 0);
        for (var i = 0; i < 10; i++)
            doorWalk.Move(1, 0, .1f);
        Check(
            doorWalk.Position.X > 3000,
            "walk passes through an open doorway into the adjacent room"
        );
        Check(!doorWalk.CanStand(new(3000, 800)), "wall beside a door remains solid");
        partition.Openings.Clear();
        partition.Openings.Add(new Window(Guid.NewGuid(), partition.Walls[^1].Id, 1500, 1000));
        var windowWalk = new WalkNavigation(partition);
        Check(!windowWalk.CanStand(new(3000, 2000)), "walk cannot pass through windows");
        var emptyWalk = new WalkNavigation(new PlanDocument());
        Check(!emptyWalk.EnterRoom(0), "walk refuses an open or empty plan without crashing");
        var noSpace = Rectangle();
        var block = new FurnitureItem(
            Guid.NewGuid(),
            "Block",
            6000,
            4000,
            1000,
            FurnitureCategory.Storage
        )
        {
            Position = new(3000, 2000),
        };
        noSpace.Furniture.Add(block);
        Check(
            !new WalkNavigation(noSpace).EnterRoom(0),
            "walk refuses a room with no available standing space"
        );
        var walkScene = InteriorSceneBuilder.BuildWalk(vm.Document);
        var perspective = new SceneProjection(walkScene);
        perspective.UpdatePerspective(new(3000, 3000, 1600), MathF.PI, -.12f, 800, 500);
        Check(
            perspective.IsPerspective && perspective.PerspectiveTriangleCount > 0,
            "first-person camera produces perspective triangles"
        );
        Check(
            perspective
                .PerspectiveTriangles.Take(perspective.PerspectiveTriangleCount)
                .All(t =>
                    float.IsFinite(t.A.X)
                    && float.IsFinite(t.B.Y)
                    && float.IsFinite(t.C.X)
                    && t.Za > 0
                    && t.Za <= 1 / WalkNavigation.NearPlane + .00001f
                ),
            "perspective vertices remain finite and in front of the near plane"
        );
        var walkRaster = new DepthRasterizer(800, 500);
        walkRaster.Render(perspective);
        Check(
            walkRaster.Pixels.Count(p => p != unchecked((int)0xFF17242A)) > 800 * 500 * .85,
            "walk renders an enclosed room without missing surfaces"
        );
        SceneFace[] nearScene =
        [
            new([new(-200, -100, -100), new(200, 500, -100), new(0, 500, 200)], "#FFFFFF"),
        ];
        var nearProjection = new SceneProjection(nearScene);
        nearProjection.UpdatePerspective(Vector3.Zero, 0, 0, 400, 300); // Y is the forward axis.
        Check(
            nearProjection.PerspectiveTriangleCount > 0
                && nearProjection
                    .PerspectiveTriangles.Take(nearProjection.PerspectiveTriangleCount)
                    .All(t => t.Za > 0 && t.Zb > 0 && t.Zc > 0),
            "triangles crossing the camera plane are clipped rather than dropped"
        );
        SceneFace[] rearScene =
        [
            new([new(-200, -200, 0), new(200, -200, 0), new(0, -200, 500)], "#FFFFFF"),
        ];
        var rearProjection = new SceneProjection(rearScene);
        rearProjection.UpdatePerspective(Vector3.Zero, 0, 0, 400, 300);
        Check(
            rearProjection.PerspectiveTriangleCount == 0,
            "geometry fully behind the walk camera is omitted"
        );
        var reverseWalkProjection = new SceneProjection(walkScene.Reverse().ToArray());
        reverseWalkProjection.UpdatePerspective(new(3000, 3000, 1600), MathF.PI, -.12f, 800, 500);
        var reverseWalkRaster = new DepthRasterizer(800, 500);
        reverseWalkRaster.Render(reverseWalkProjection);
        Check(
            walkRaster.Pixels.SequenceEqual(reverseWalkRaster.Pixels),
            "perspective depth is independent of submission order"
        );
        var projectionStart = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 60; i++)
            perspective.UpdatePerspective(new(3000, 3000, 1600), i * .01f, -.1f, 800, 500, true);
        Check(
            GC.GetAllocatedBytesForCurrentThread() - projectionStart < 10000,
            "first-person projection reuses triangle and camera buffers"
        );
        var planBeforeWalk = planFiles.Serialize(vm.Document);
        var isolatedWalk = new WalkNavigation(vm.Document);
        isolatedWalk.EnterRoom(0);
        isolatedWalk.Move(1, 0, .1f);
        InteriorSceneBuilder.BuildWalk(vm.Document);
        Check(
            planFiles.Serialize(vm.Document) == planBeforeWalk,
            "walk and open door visuals never modify the saved project"
        );
        var previousPosition = isolatedWalk.Position;
        Check(
            !isolatedWalk.EnterRoom(999) && isolatedWalk.Position == previousPosition,
            "invalid room entry preserves the visitor position"
        );
        var walkLPlan = new PlanDocument();
        for (var i = 0; i < concave.Length; i++)
            walkLPlan.Walls.Add(new(Guid.NewGuid(), concave[i], concave[(i + 1) % concave.Length]));
        walkLPlan.RefreshRooms();
        var concaveWalk = new WalkNavigation(walkLPlan);
        Check(
            concaveWalk.EnterRoom(0) && concaveWalk.CanStand(concaveWalk.Position),
            "walk finds a valid spawn in a concave room"
        );
        partition.Openings.Clear();
        partition.Openings.Add(new Door(Guid.NewGuid(), partition.Walls[^1].Id, 1750, 300));
        var narrowWalk = new WalkNavigation(partition);
        Check(
            !narrowWalk.CanStand(new(3000, 1900)),
            "a doorway narrower than the visitor is not passable"
        );
        var nearRaster = new DepthRasterizer(400, 300);
        nearRaster.Render(nearProjection);
        Check(
            nearRaster.Pixels.Any(p => p == unchecked((int)0xFFFFFFFF)),
            "near-clipped triangles produce visible pixels"
        );
        var perspectiveWatch = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 30; i++)
        {
            perspective.UpdatePerspective(
                new(3000, 3000, 1600),
                MathF.PI + i * .005f,
                -.12f,
                800,
                500,
                true
            );
            walkRaster.Render(perspective);
        }
        perspectiveWatch.Stop();
        Console.WriteLine(
            $"PERF first-person projection and raster at 800x500: {perspectiveWatch.Elapsed.TotalMilliseconds / 30:F2} ms/frame"
        );
        Console.WriteLine($"All {count} checks passed.");
    }
}
