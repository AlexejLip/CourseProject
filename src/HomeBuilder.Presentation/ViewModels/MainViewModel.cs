using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HomeBuilder.Application;
using HomeBuilder.Application.Abstractions;
using HomeBuilder.Domain;

namespace HomeBuilder.Presentation.ViewModels;

public enum PlanTool
{
    Select,
    Wall,
    Door,
    Window,
    Furniture,
}

public partial class MainViewModel : ObservableObject
{
    public PlanDocument Document { get; } = new();
    private readonly Stack<string> undo = new();
    private readonly Stack<string> redo = new();
    private string savedState = "";
    private string? moveState;
    private readonly IPlanSerializer serializer;
    private readonly IPlanExporter exporter;
    private readonly IPlanRepository repository;
    private readonly IPlanRecoveryStore recovery;
    private readonly ICatalogProvider Catalog;

    [ObservableProperty]
    private string status = "Готово. Выберите объект или начните рисовать стены.";

    [ObservableProperty]
    private string roomSummary = "";

    [ObservableProperty]
    private FloorOption? selectedFloor;

    [ObservableProperty]
    private ColorOption? editColor;

    [ObservableProperty]
    private bool isOpeningSelected;

    [ObservableProperty]
    private bool isDoorSelected;

    [ObservableProperty]
    private decimal? editOpeningWidth = 900;

    [ObservableProperty]
    private OpeningModel? editOpeningModel;

    [ObservableProperty]
    private bool editOpensInward = true;
    private bool syncingFloor;

    [ObservableProperty]
    private bool gridSnap = true;

    [ObservableProperty]
    private bool angleSnap = true;

    [ObservableProperty]
    private bool showDimensions = true;

    [ObservableProperty]
    private bool showGrid = true;

    [ObservableProperty]
    private string documentName = "Новый план";

    [ObservableProperty]
    private bool isDirty;

    [ObservableProperty]
    private string selectionTitle = "Ничего не выбрано";

    [ObservableProperty]
    private string selectionDetails = "Нажмите на мебель, стену или проём на плане.";

    [ObservableProperty]
    private bool hasSelection;

    [ObservableProperty]
    private bool isFurnitureSelected;

    [ObservableProperty]
    private bool isWallSelected;

    [ObservableProperty]
    private decimal? editWallLength = 1000;

    [ObservableProperty]
    private decimal? editWallThickness = 120;

    [ObservableProperty]
    private int selectedRoomIndex;

    [ObservableProperty]
    private string editName = "";

    [ObservableProperty]
    private decimal? editWidth = 1000;

    [ObservableProperty]
    private decimal? editDepth = 1000;

    [ObservableProperty]
    private decimal? editRotation;

    [ObservableProperty]
    private decimal? wallThickness = 120;

    [ObservableProperty]
    private int sidebarTab;

    [ObservableProperty]
    private decimal? editCornerRadius;

    [ObservableProperty]
    private decimal? cornerRadius = 400;

    [ObservableProperty]
    private bool roundAtEnd = true;

    [ObservableProperty]
    private bool inspectorVisible = true;

    [ObservableProperty]
    private int selectedLevelIndex;

    [ObservableProperty]
    private string levelNameDraft = "Этаж 1";

    [ObservableProperty]
    private decimal? levelHeightDraft = 3000;
    private bool syncingLevel;
    public Guid? SelectionId { get; private set; }
    public string? FilePath { get; private set; }
    public event Action? DocumentChanged;
    public event Action? FitRequested;
    public event Action? ThreeDRequested;
    public string WindowTitle =>
        $"{(IsDirty ? "● " : "")}{DocumentName} — HomeBuilder · Планировщик";
    public string Statistics =>
        $"{Document.Rooms.Count} комнат  ·  {Document.Rooms.Sum(r => r.AreaSquareMeters):F1} м²  ·  {Document.Walls.Count} стен  ·  {Document.Furniture.Count} предметов";
    public string CollisionSummary
    {
        get
        {
            var n = Document.Furniture.Count(IsColliding);
            return n == 0
                ? "Пересечений не обнаружено"
                : $"Пересечения: {n} предметов — выделены красным";
        }
    }
    public string[] RoomNames =>
        Document.Rooms.Select(r => $"{r.Name} · {r.AreaSquareMeters:F1} м²").ToArray();
    public ObservableCollection<string> LevelNames { get; } = [];
    public string LevelSummary =>
        $"{Document.Levels.Count} этажей в проекте · {Document.ActiveLevel.Name}";
    public bool CanRemoveLevel => Document.Levels.Count > 1;
    public OpeningModel[] EditOpeningModels =>
        IsDoorSelected ? Editor.DoorModels : Editor.WindowModels;

    public MainViewModel(
        IPlanSerializer serializer,
        IPlanExporter exporter,
        IPlanRepository repository,
        IPlanRecoveryStore recovery,
        ICatalogProvider catalog
    )
    {
        this.serializer = serializer;
        this.exporter = exporter;
        this.repository = repository;
        this.recovery = recovery;
        Catalog = catalog;
        Editor = new EditorToolbarViewModel(catalog, Undo, Redo);
        Editor.ToolChanged += OnToolChanged;
        SelectedFloor = Catalog.Floors[0];
        NewDemo();
    }

    public EditorToolbarViewModel Editor { get; }

    public string RecoveryPath => recovery.FilePath;

    public string SerializeDocument() => serializer.Serialize(Document);

    public void ValidateDocument(string json) => serializer.Deserialize(json);

    public Task SavePlanAsync(string path) => repository.SaveAsync(Document, path);

    public void SaveSvg(string path) => File.WriteAllText(path, exporter.ExportSvg(Document));

    public void WriteRecovery(string state) => recovery.Write(state);

    partial void OnSelectedLevelIndexChanged(int value)
    {
        if (syncingLevel || value < 0 || value >= Document.Levels.Count)
            return;
        Document.ActiveLevelIndex = value;
        SelectionId = null;
        moveState = null;
        SetTool(PlanTool.Select);
        Refresh();
        FitRequested?.Invoke();
        Status = $"Открыт {Document.ActiveLevel.Name}.";
    }

    partial void OnIsDirtyChanged(bool value) => OnPropertyChanged(nameof(WindowTitle));

    partial void OnDocumentNameChanged(string value) => OnPropertyChanged(nameof(WindowTitle));

    partial void OnShowGridChanged(bool value) => DocumentChanged?.Invoke();

    partial void OnShowDimensionsChanged(bool value) => DocumentChanged?.Invoke();

    public void SetTool(PlanTool tool)
    {
        Editor.SetTool(tool);
    }

    private void OnToolChanged(PlanTool value)
    {
        if (value == PlanTool.Furniture)
            SidebarTab = 0;
        if (value is PlanTool.Wall or PlanTool.Door or PlanTool.Window)
            SidebarTab = 1;
        Status = $"Инструмент: {Editor.ToolName}. Esc — завершить действие.";
        DocumentChanged?.Invoke();
    }

    private void Change(Action action)
    {
        var before = serializer.Serialize(Document);
        action();
        var after = serializer.Serialize(Document);
        if (before != after)
        {
            undo.Push(before);
            redo.Clear();
        }
        Refresh();
    }

    private void Refresh()
    {
        Document.RefreshRooms();
        IsDirty = serializer.Serialize(Document, false) != savedState;
        syncingLevel = true;
        try
        {
            while (LevelNames.Count > Document.Levels.Count)
                LevelNames.RemoveAt(LevelNames.Count - 1);
            for (var i = 0; i < Document.Levels.Count; i++)
                if (i >= LevelNames.Count)
                    LevelNames.Add(Document.Levels[i].Name);
                else if (LevelNames[i] != Document.Levels[i].Name)
                    LevelNames[i] = Document.Levels[i].Name;
            SelectedLevelIndex = Document.ActiveLevelIndex;
        }
        finally
        {
            syncingLevel = false;
        }
        LevelNameDraft = Document.ActiveLevel.Name;
        LevelHeightDraft = (decimal)Document.ActiveLevel.StoreyHeight;
        RoomSummary =
            Document.Rooms.Count == 0
                ? "Замкните стены, чтобы рассчитать площадь."
                : string.Join(
                    "\n",
                    Document.Rooms.Select(r =>
                        $"{r.Name}   {r.AreaSquareMeters:F1} м²\nПериметр {r.PerimeterMeters:F1} м"
                    )
                );
        foreach (
            var p in new[]
            {
                nameof(Statistics),
                nameof(CollisionSummary),
                nameof(RoomNames),
                nameof(LevelSummary),
                nameof(CanRemoveLevel),
            }
        )
            OnPropertyChanged(p);
        Editor.NotifyHistoryChanged(undo.Count > 0, redo.Count > 0);
        if (SelectedRoomIndex < 0 || SelectedRoomIndex >= Document.Rooms.Count)
            SelectedRoomIndex = 0;
        SyncFloor();
        UpdateSelection();
        DocumentChanged?.Invoke();
    }

    private void Reset(PlanDocument d, string name, string? path)
    {
        serializer.CopyTo(d, Document);
        undo.Clear();
        redo.Clear();
        SelectionId = null;
        moveState = null;
        FilePath = path;
        DocumentName = name;
        savedState = serializer.Serialize(Document, false);
        Refresh();
        FitRequested?.Invoke();
    }

    public void NewBlank()
    {
        Reset(new(), "Новый план", null);
        Status = "Новый план. Инструмент «Стены»: отметьте углы комнаты, Enter — замкнуть.";
        SetTool(PlanTool.Wall);
    }

    public void NewDemo()
    {
        var d = new PlanDocument();
        var p = new[]
        {
            new Vector2(0, 0),
            new Vector2(6000, 0),
            new Vector2(6000, 4200),
            new Vector2(0, 4200),
        };
        for (var i = 0; i < 4; i++)
            d.Walls.Add(new(Guid.NewGuid(), p[i], p[(i + 1) % 4]));
        d.Openings.Add(new Door(Guid.NewGuid(), d.Walls[2].Id, 700));
        d.Openings.Add(new Window(Guid.NewGuid(), d.Walls[0].Id, 2100, 1800));
        d.Furniture.Add(Catalog.Model("sofa-3").Create(new(1700, 900)));
        d.Furniture.Add(Catalog.Model("dining").Create(new(4400, 2900)));
        d.Furniture.Add(Catalog.Model("armchair").Create(new(950, 2700)));
        d.RefreshRooms();
        d.Floors[Room.Key(d.Rooms.First())] = Catalog.Floors[0].Finish;
        Reset(d, "Демонстрационный план", null);
        Status = "Добро пожаловать в HomeBuilder. План можно редактировать и сохранить в файл.";
    }

    public void LoadJson(string json, string path)
    {
        var d = serializer.Deserialize(json);
        Reset(d, Path.GetFileNameWithoutExtension(path), path);
        Status = "План открыт.";
    }

    public void MarkSaved(string path)
    {
        FilePath = path;
        DocumentName = Path.GetFileNameWithoutExtension(path);
        savedState = serializer.Serialize(Document, false);
        IsDirty = false;
        Status = "Проект со всеми этажами сохранён.";
    }

    public void MarkRecovered()
    {
        FilePath = null;
        DocumentName = "Восстановленный проект";
        savedState = "";
        IsDirty = true;
        Status = "Автокопия восстановлена. Сохраните проект в отдельный файл.";
    }

    [RelayCommand]
    private void AddLevel() => CreateLevel(false);

    [RelayCommand]
    private void DuplicateLevel() => CreateLevel(true);

    private void CreateLevel(bool copy)
    {
        if (Document.Levels.Count >= 20)
        {
            Status = "В одном проекте можно создать до 20 этажей.";
            return;
        }
        var level = new PlanLevel { Name = $"Этаж {Document.Levels.Count + 1}" };
        if (copy)
        {
            var original = Document.ActiveLevel;
            level.StoreyHeight = original.StoreyHeight;
            var ids = original.Walls.ToDictionary(w => w.Id, _ => Guid.NewGuid());
            level.Walls.AddRange(original.Walls.Select(w => w with { Id = ids[w.Id] }));
            level.Openings.AddRange(
                original.Openings.Select(o =>
                    o is Door door
                        ? (Opening)(door with { Id = Guid.NewGuid(), WallId = ids[o.WallId] })
                        : ((Window)o) with
                        {
                            Id = Guid.NewGuid(),
                            WallId = ids[o.WallId],
                        }
                )
            );
            foreach (var f in original.Furniture)
                level.Furniture.Add(
                    new(Guid.NewGuid(), f.Name, f.Width, f.Depth, f.Height, f.Category)
                    {
                        Position = f.Position,
                        RotationDegrees = f.RotationDegrees,
                        ColorHex = f.ColorHex,
                        CatalogId = f.CatalogId,
                        CornerRadius = f.CornerRadius,
                    }
                );
            foreach (var (key, finish) in original.Floors)
                level.Floors[key] = finish;
        }
        Change(() =>
        {
            Document.Levels.Add(level);
            Document.ActiveLevelIndex = Document.Levels.Count - 1;
            SelectionId = null;
        });
        FitRequested?.Invoke();
        Status = copy
            ? "Этаж скопирован вместе с мебелью и материалами."
            : "Новый этаж добавлен. Постройте стены или отмените действие Ctrl+Z.";
    }

    [RelayCommand]
    private void RemoveLevel()
    {
        if (Document.Levels.Count < 2)
        {
            Status = "В проекте должен остаться хотя бы один этаж.";
            return;
        }
        var index = Document.ActiveLevelIndex;
        Change(() =>
        {
            Document.Levels.RemoveAt(index);
            Document.ActiveLevelIndex = Math.Min(index, Document.Levels.Count - 1);
            SelectionId = null;
        });
        FitRequested?.Invoke();
        Status = "Этаж удалён. Ctrl+Z восстанавливает его содержимое.";
    }

    [RelayCommand]
    private void RenameLevel()
    {
        var name = LevelNameDraft.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 80)
        {
            Status = "Название этажа должно содержать от 1 до 80 символов.";
            return;
        }
        if (LevelHeightDraft is null || LevelHeightDraft < 2200 || LevelHeightDraft > 10000)
        {
            Status = "Высота этажа должна быть от 2200 до 10000 мм.";
            return;
        }
        var levelHeight = LevelHeightDraft.Value;
        Change(() =>
        {
            Document.ActiveLevel.Name = name;
            Document.ActiveLevel.StoreyHeight = (float)levelHeight;
        });
        Status = "Параметры этажа изменены.";
    }

    public void AddWall(Vector2 a, Vector2 b)
    {
        if (Vector2.Distance(a, b) < 50)
            return;
        if (
            Document.Walls.Any(w =>
                (Vector2.Distance(w.Start, a) < 1 && Vector2.Distance(w.End, b) < 1)
                || (Vector2.Distance(w.Start, b) < 1 && Vector2.Distance(w.End, a) < 1)
            )
        )
        {
            Status = "Такая стена уже существует.";
            return;
        }
        if (WallThickness is null)
        {
            Status = "Укажите толщину новой стены от 50 до 1000 мм.";
            return;
        }
        Change(() => Document.Walls.Add(new(Guid.NewGuid(), a, b, (float)WallThickness.Value)));
    }

    public void AddOpening(WallSegment wall, Vector2 point, bool door)
    {
        var model = door
            ? Editor.SelectedDoorModel ?? Catalog.Doors[0]
            : Editor.SelectedWindowModel ?? Catalog.Windows[1];
        var width = model.Width;
        if (wall.Length < width)
        {
            Status = "Стена слишком короткая для выбранного проёма.";
            return;
        }
        if (model.Height + model.Sill > wall.Height)
        {
            Status = "Проём выше стены.";
            return;
        }
        var t =
            Vector2.Dot(point - wall.Start, wall.End - wall.Start) / (wall.Length * wall.Length);
        var offset = Math.Clamp(t * wall.Length - width / 2, 0, wall.Length - width);
        if (
            Document.Openings.Any(o =>
                o.WallId == wall.Id
                && offset < o.Offset + o.Width + 50
                && offset + width + 50 > o.Offset
            )
        )
        {
            Status = "Здесь уже есть проём. Выберите свободный участок стены.";
            return;
        }
        Opening item = door
            ? new Door(Guid.NewGuid(), wall.Id, offset, model.Width, model.Height)
            {
                StyleId = model.Id,
                ColorHex = Editor.SelectedFurnitureColor?.Hex ?? "#C3A17B",
            }
            : new Window(Guid.NewGuid(), wall.Id, offset, model.Width, model.Height, model.Sill)
            {
                StyleId = model.Id,
                ColorHex = "#4CA9C4",
            };
        Change(() => Document.Openings.Add(item));
        Select(item.Id);
        Status = $"{model.Name} добавлен.";
    }

    public FurnitureItem PlaceFurniture(Vector2 p)
    {
        var model = Editor.SelectedFurnitureModel;
        if (model is null)
        {
            model =
                Catalog.Furniture.FirstOrDefault(x => x.Family == Editor.SelectedFurniture)
                ?? Catalog.Furniture[1];
        }
        var f = model.Create(p);
        if (Editor.SelectedFurnitureColor is not null)
            f.ColorHex = Editor.SelectedFurnitureColor.Hex;
        Change(() => Document.Furniture.Add(f));
        Select(f.Id);
        Status = $"Размещено: {f.Name}.";
        return f;
    }

    partial void OnSelectedRoomIndexChanged(int value) => SyncFloor();

    private void SyncFloor()
    {
        syncingFloor = true;
        try
        {
            var r = Document.Rooms.ElementAtOrDefault(SelectedRoomIndex);
            SelectedFloor = r is null
                ? Catalog.Floors[0]
                : Catalog.Floors.FirstOrDefault(f => f.Name == Document.FloorFor(r).Name)
                    ?? Catalog.Floors[0];
        }
        finally
        {
            syncingFloor = false;
        }
    }

    partial void OnSelectedFloorChanged(FloorOption? value)
    {
        if (syncingFloor || value is null || Document.Rooms.Count == 0)
            return;
        var room = Document.Rooms.ElementAtOrDefault(SelectedRoomIndex);
        if (room is null)
            return;
        Change(() => Document.Floors[Room.Key(room)] = value.Finish);
        Status = $"Покрытие пола: {value.Name}.";
    }

    public void Select(Guid? id)
    {
        SelectionId = id;
        UpdateSelection();
        DocumentChanged?.Invoke();
    }

    private FurnitureItem? SelectedItem => Document.Furniture.Find(f => f.Id == SelectionId);

    private void UpdateSelection()
    {
        var f = SelectedItem;
        var w = Document.Walls.Find(w => w.Id == SelectionId);
        var o = Document.Openings.Find(o => o.Id == SelectionId);
        HasSelection = f is not null || w is not null || o is not null;
        IsFurnitureSelected = f is not null;
        IsWallSelected = w is not null;
        IsOpeningSelected = o is not null;
        IsDoorSelected = o is Door;
        OnPropertyChanged(nameof(EditOpeningModels));
        SelectionTitle =
            f?.Name
            ?? (
                w is not null ? "Стена"
                : o is Door ? "Дверь"
                : o is Window ? "Окно"
                : "Ничего не выбрано"
            );
        SelectionDetails =
            f is not null
                ? $"{f.Width:F0} × {f.Depth:F0} мм · {f.RotationDegrees:F0}°\nX {f.Position.X:F0} · Y {f.Position.Y:F0} мм"
            : w is not null ? $"Длина {w.Length / 1000:F2} м\nТолщина {w.Thickness:F0} мм"
            : o is not null ? $"Ширина {o.Width:F0} мм\nВысота {o.Height:F0} мм"
            : "Нажмите на объект на плане. Перетаскивайте мебель мышью.";
        if (f is not null)
        {
            EditName = f.Name;
            EditWidth = (decimal)f.Width;
            EditDepth = (decimal)f.Depth;
            EditRotation = (decimal)f.RotationDegrees;
            EditColor = Catalog.Colors.FirstOrDefault(c => c.Hex == f.ColorHex);
            EditCornerRadius = (decimal)f.CornerRadius;
        }
        if (w is not null)
        {
            EditWallLength = (decimal)w.Length;
            EditWallThickness = (decimal)w.Thickness;
        }
        if (o is not null)
        {
            EditOpeningWidth = (decimal)o.Width;
            EditOpeningModel =
                EditOpeningModels.FirstOrDefault(m => m.Id == o.StyleId) ?? EditOpeningModels[0];
            EditOpensInward = o is not Door door || door.OpensInward;
        }
    }

    public void BeginFurnitureMove()
    {
        moveState = serializer.Serialize(Document);
    }

    public void MoveFurniture(FurnitureItem f, Vector2 p)
    {
        f.Position = p;
        DocumentChanged?.Invoke();
    }

    public void CommitFurnitureMove(FurnitureItem f, Vector2 before)
    {
        if (moveState is not null && serializer.Serialize(Document) != moveState)
        {
            undo.Push(moveState);
            redo.Clear();
        }
        moveState = null;
        Refresh();
    }

    public void RotateFurniture(FurnitureItem f, float degrees) =>
        Change(() => f.RotationDegrees = (f.RotationDegrees + degrees + 360) % 360);

    public void NudgeSelection(Vector2 delta)
    {
        if (SelectedItem is { } f)
            Change(() => f.Position += delta);
    }

    public FurnitureItem? HitFurniture(Vector2 p) =>
        Document
            .Furniture.OrderBy(f => f.CatalogId.StartsWith("rug") ? 0 : 1)
            .LastOrDefault(f => GeometryMath.ContainsPoint(p, f.Footprint));

    public WallSegment? HitWall(Vector2 p) =>
        Document
            .Walls.OrderBy(w => GeometryMath.DistanceToSegment(p, w.Start, w.End))
            .FirstOrDefault(w => GeometryMath.DistanceToSegment(p, w.Start, w.End) < 160);

    public Opening? HitOpening(Vector2 p) =>
        Document.Openings.LastOrDefault(o =>
        {
            var w = Document.Walls.Find(w => w.Id == o.WallId);
            return w is not null
                && GeometryMath.DistanceToSegment(
                    p,
                    w.Start + w.Direction * o.Offset,
                    w.Start + w.Direction * (o.Offset + o.Width)
                ) < 180;
        });

    public bool IsColliding(FurnitureItem f) =>
        !f.CatalogId.StartsWith("rug")
        && (
            Document.Furniture.Any(o =>
                o.Id != f.Id
                && !o.CatalogId.StartsWith("rug")
                && GeometryMath.PolygonsIntersect(f.Footprint, o.Footprint)
            )
            || Document.Walls.Any(w =>
                GeometryMath.PolygonsIntersect(f.Footprint, WallFootprint(w))
            )
        );

    private static Vector2[] WallFootprint(WallSegment w)
    {
        var d = w.End - w.Start;
        var n = Vector2.Normalize(new(-d.Y, d.X)) * w.Thickness / 2;
        return [w.Start + n, w.End + n, w.End - n, w.Start - n];
    }

    private void Undo()
    {
        if (!undo.TryPop(out var s))
            return;
        redo.Push(serializer.Serialize(Document));
        RestoreHistory(s);
        Status = "Действие отменено.";
    }

    private void Redo()
    {
        if (!redo.TryPop(out var s))
            return;
        undo.Push(serializer.Serialize(Document));
        RestoreHistory(s);
        Status = "Действие повторено.";
    }

    private void RestoreHistory(string state)
    {
        var previous = Document.ActiveLevel.Id;
        serializer.CopyTo(serializer.Deserialize(state), Document);
        moveState = null;
        if (previous != Document.ActiveLevel.Id)
        {
            SelectionId = null;
            SetTool(PlanTool.Select);
        }
        Refresh();
        if (previous != Document.ActiveLevel.Id)
            FitRequested?.Invoke();
    }

    [RelayCommand]
    private void DeleteSelection()
    {
        if (!HasSelection)
            return;
        var id = SelectionId;
        Change(() =>
        {
            Document.Furniture.RemoveAll(f => f.Id == id);
            Document.Openings.RemoveAll(o => o.Id == id || o.WallId == id);
            Document.Walls.RemoveAll(w => w.Id == id);
            SelectionId = null;
        });
        Status = "Объект удалён. Ctrl+Z — отменить.";
    }

    [RelayCommand]
    private void RotateSelection()
    {
        if (SelectedItem is { } f)
            RotateFurniture(f, 90);
    }

    [RelayCommand]
    private void DuplicateSelection()
    {
        if (SelectedItem is not { } f)
            return;
        var copy = new FurnitureItem(Guid.NewGuid(), f.Name, f.Width, f.Depth, f.Height, f.Category)
        {
            Position = f.Position + new Vector2(300, 300),
            RotationDegrees = f.RotationDegrees,
            ColorHex = f.ColorHex,
            CatalogId = f.CatalogId,
            CornerRadius = f.CornerRadius,
        };
        Change(() => Document.Furniture.Add(copy));
        Select(copy.Id);
    }

    [RelayCommand]
    private void ApplyProperties()
    {
        if (SelectedItem is not { } f)
            return;
        if (
            string.IsNullOrWhiteSpace(EditName)
            || EditName.Length > 200
            || EditWidth is null
            || EditWidth < 100
            || EditWidth > 20000
            || EditDepth is null
            || EditDepth < 100
            || EditDepth > 20000
            || EditRotation is null
        )
        {
            Status = "Укажите название и размеры от 100 до 20 000 мм.";
            return;
        }
        var width = EditWidth.Value;
        var depth = EditDepth.Value;
        var rotation = EditRotation.Value;
        if (
            EditCornerRadius is null
            || EditCornerRadius < 0
            || EditCornerRadius > Math.Min(width, depth) / 2
        )
        {
            Status = "Радиус мебели не должен превышать половину меньшего размера.";
            return;
        }
        var cornerRadius = EditCornerRadius.Value;
        Change(() =>
        {
            f.Name = EditName.Trim();
            f.Width = (float)width;
            f.Depth = (float)depth;
            f.RotationDegrees = (float)((rotation % 360 + 360) % 360);
            f.CornerRadius = (float)cornerRadius;
            if (EditColor is not null)
                f.ColorHex = EditColor.Hex;
        });
        Status = "Свойства применены.";
    }

    [RelayCommand]
    private void RoundCorner()
    {
        if (SelectionId is not { } id)
            return;
        if (CornerRadius is null)
        {
            Status = "Укажите радиус скругления от 50 до 10 000 мм.";
            return;
        }
        var edit = CornerRounding.Prepare(
            Document,
            id,
            RoundAtEnd,
            (float)CornerRadius.Value,
            out var message
        );
        if (edit is null)
        {
            Status = message;
            return;
        }
        var finishes = Document
            .Rooms.Select(r =>
                (
                    Boundary: r.Boundary.ToArray(),
                    Center: r.Boundary.Aggregate(Vector2.Zero, (s, p) => s + p) / r.Boundary.Count,
                    Finish: Document.FloorFor(r)
                )
            )
            .ToArray();
        Change(() =>
        {
            Document.Walls.Clear();
            Document.Walls.AddRange(edit.Walls);
            Document.Openings.Clear();
            Document.Openings.AddRange(edit.Openings);
            Document.RefreshRooms();
            foreach (var room in Document.Rooms)
            {
                var center =
                    room.Boundary.Aggregate(Vector2.Zero, (s, p) => s + p) / room.Boundary.Count;
                var old = finishes
                    .OrderBy(f => Vector2.Distance(f.Center, center))
                    .FirstOrDefault();
                if (old.Finish is not null)
                    Document.Floors[Room.Key(room)] = old.Finish;
            }
        });
        Status = message;
    }

    [RelayCommand]
    private void ToggleInspector() => InspectorVisible = !InspectorVisible;

    [RelayCommand]
    private void ApplyOpeningProperties()
    {
        var o = Document.Openings.Find(x => x.Id == SelectionId);
        if (o is null || EditOpeningModel is null)
            return;
        var w = Document.Walls.First(x => x.Id == o.WallId);
        if (EditOpeningWidth is null)
        {
            Status = "Укажите ширину проёма от 400 до 6000 мм.";
            return;
        }
        var width = (float)EditOpeningWidth.Value;
        var m = EditOpeningModel;
        if (width < 400 || width > w.Length || m.Height + m.Sill > w.Height)
        {
            Status = "Проём не помещается в стене.";
            return;
        }
        var offset = Math.Clamp(o.Offset + (o.Width - width) / 2, 0, w.Length - width);
        if (
            Document.Openings.Any(other =>
                other.Id != o.Id
                && other.WallId == o.WallId
                && offset < other.Offset + other.Width + 50
                && offset + width + 50 > other.Offset
            )
        )
        {
            Status = "Проём перекрывает соседний. Уменьшите ширину.";
            return;
        }
        Opening updated =
            o is Door
                ? new Door(o.Id, o.WallId, offset, width, m.Height, EditOpensInward)
                {
                    StyleId = m.Id,
                    ColorHex = o.ColorHex,
                }
                : new Window(o.Id, o.WallId, offset, width, m.Height, m.Sill)
                {
                    StyleId = m.Id,
                    ColorHex = o.ColorHex,
                };
        Change(() => Document.Openings[Document.Openings.IndexOf(o)] = updated);
        Status = "Проём обновлён.";
    }

    [RelayCommand]
    private void ApplyWallProperties()
    {
        if (Document.Walls.Find(w => w.Id == SelectionId) is not { } w)
            return;
        if (
            EditWallLength is null
            || EditWallLength < 100
            || EditWallLength > 100000
            || EditWallThickness is null
            || EditWallThickness < 50
            || EditWallThickness > 1000
        )
        {
            Status = "Длина стены: 100–100 000 мм. Толщина: 50–1 000 мм.";
            return;
        }
        var wallLength = EditWallLength.Value;
        var wallThickness = EditWallThickness.Value;
        if (Document.Openings.Any(o => o.WallId == w.Id && o.Offset + o.Width > (float)wallLength))
        {
            Status = "Нельзя укоротить стену за границу существующего проёма.";
            return;
        }
        // Keep joined endpoints together when adjusting the wall length.
        var end = w.Start + w.Direction * (float)wallLength;
        if (
            Document.Walls.Any(other =>
                other.Id != w.Id
                && (
                    Vector2.Distance(other.Start, w.End) < 1
                    || Vector2.Distance(other.End, w.End) < 1
                )
                && Vector2.Distance(
                    Vector2.Distance(other.Start, w.End) < 1 ? other.End : other.Start,
                    end
                ) < 50
            )
        )
        {
            Status = "Изменение создаст стену нулевой длины.";
            return;
        }
        var updated = Document
            .Walls.Select(other =>
                other.Id == w.Id
                    ? w with
                    {
                        End = end,
                        Thickness = (float)wallThickness,
                    }
                    : other with
                    {
                        Start = Vector2.Distance(other.Start, w.End) < 1 ? end : other.Start,
                        End = Vector2.Distance(other.End, w.End) < 1 ? end : other.End,
                    }
            )
            .ToArray();
        if (
            updated.Any(wall =>
                Document.Openings.Any(o => o.WallId == wall.Id && o.Offset + o.Width > wall.Length)
            )
        )
        {
            Status = "Проём на соседней стене не помещается после изменения.";
            return;
        }
        Change(() =>
        {
            Document.Walls.Clear();
            Document.Walls.AddRange(updated);
        });
        Status = "Размеры стены обновлены. Смежные стены соединены.";
    }

    [RelayCommand]
    private void Fit() => FitRequested?.Invoke();

    [RelayCommand]
    private void ShowThreeD() => ThreeDRequested?.Invoke();

    [RelayCommand]
    private void UseWallTool() => SetTool(PlanTool.Wall);

    [RelayCommand]
    private void UseSelectTool() => SetTool(PlanTool.Select);

    [RelayCommand]
    private void UseDoorTool() => SetTool(PlanTool.Door);

    [RelayCommand]
    private void UseWindowTool() => SetTool(PlanTool.Window);

    [RelayCommand]
    private void UseFurnitureTool() => SetTool(PlanTool.Furniture);

    [RelayCommand]
    private void GenerateLayouts()
    {
        var room = Document.Rooms.ElementAtOrDefault(SelectedRoomIndex);
        if (room is null)
        {
            Status = "Сначала замкните стены в комнату.";
            return;
        }
        var kind = Editor.SelectedRoomType switch
        {
            "Спальня" => RoomType.Bedroom,
            "Кухня" => RoomType.Kitchen,
            "Кабинет" => RoomType.Office,
            _ => RoomType.LivingRoom,
        };
        var plan = SmartLayout.Generate(Document, room, kind, Editor.SelectedLayout, Catalog);
        if (plan.Items.Count == 0)
        {
            Status = plan.Explanation;
            return;
        }
        Change(() => Document.Furniture.AddRange(plan.Items));
        Status = $"Расстановка: {plan.Items.Count} предметов. {plan.Explanation}";
    }
}
