using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HomeBuilder.Domain;

namespace HomeBuilder.Presentation.ViewModels;

public partial class EditorToolbarViewModel : ObservableObject
{
    private readonly ICatalogProvider catalog;
    private readonly Action undo;
    private readonly Action redo;

    [ObservableProperty]
    private PlanTool activeTool = PlanTool.Select;

    [ObservableProperty]
    private string selectedFurniture = "Диван";

    [ObservableProperty]
    private FurnitureSpec? selectedFurnitureModel;

    [ObservableProperty]
    private ColorOption? selectedFurnitureColor;

    [ObservableProperty]
    private OpeningModel? selectedDoorModel;

    [ObservableProperty]
    private OpeningModel? selectedWindowModel;

    [ObservableProperty]
    private string catalogQuery = "";

    [ObservableProperty]
    private string catalogFamily = "Все";

    [ObservableProperty]
    private string selectedLayout = "Простор";

    [ObservableProperty]
    private string selectedRoomType = "Гостиная";

    public EditorToolbarViewModel(ICatalogProvider catalog, Action undo, Action redo)
    {
        this.catalog = catalog;
        this.undo = undo;
        this.redo = redo;
        UndoCommand = new RelayCommand(undo, () => CanUndo);
        RedoCommand = new RelayCommand(redo, () => CanRedo);
        SelectedFurnitureModel = catalog.Model("sofa-3");
        SelectedFurnitureColor = catalog.Colors[0];
        SelectedDoorModel = catalog.Doors[0];
        SelectedWindowModel = catalog.Windows[1];
    }

    public event Action<PlanTool>? ToolChanged;

    public IRelayCommand UndoCommand { get; }
    public IRelayCommand RedoCommand { get; }
    public bool CanUndo { get; private set; }
    public bool CanRedo { get; private set; }
    public string[] FurnitureCatalog =>
        catalog.Furniture.Select(f => f.Family).Distinct().ToArray();
    public FurnitureSpec[] FurnitureModels =>
        catalog.Furniture.Where(f => f.Family == SelectedFurniture).ToArray();
    public string[] CatalogFamilies => new[] { "Все" }.Concat(FurnitureCatalog).ToArray();
    public FurnitureSpec[] CatalogResults =>
        catalog
            .Furniture.Where(f =>
                (CatalogFamily == "Все" || f.Family == CatalogFamily)
                && (
                    string.IsNullOrWhiteSpace(CatalogQuery)
                    || f.Name.Contains(CatalogQuery, StringComparison.CurrentCultureIgnoreCase)
                    || f.Family.Contains(CatalogQuery, StringComparison.CurrentCultureIgnoreCase)
                )
            )
            .ToArray();
    public string CatalogResultSummary =>
        $"{CatalogResults.Length} моделей · выберите и разместите";
    public string FurnitureModelDetails =>
        SelectedFurnitureModel is { } m
            ? $"{m.Width:F0} × {m.Depth:F0} × {m.Height:F0} мм"
            : "Выберите подвид мебели";
    public ColorOption[] FurnitureColors => catalog.Colors.ToArray();
    public FloorOption[] FloorOptions => catalog.Floors.ToArray();
    public OpeningModel[] DoorModels => catalog.Doors.ToArray();
    public OpeningModel[] WindowModels => catalog.Windows.ToArray();
    public string[] LayoutOptions { get; } = ["Простор", "Хранение", "Симметрия"];
    public string[] RoomTypeOptions { get; } = ["Гостиная", "Спальня", "Кухня", "Кабинет"];
    public string ToolName =>
        ActiveTool switch
        {
            PlanTool.Wall => "Стены",
            PlanTool.Door => "Двери",
            PlanTool.Window => "Окна",
            PlanTool.Furniture => "Мебель",
            _ => "Выбор",
        };
    public bool SelectActive => ActiveTool == PlanTool.Select;
    public bool WallActive => ActiveTool == PlanTool.Wall;
    public bool DoorActive => ActiveTool == PlanTool.Door;
    public bool WindowActive => ActiveTool == PlanTool.Window;
    public bool FurnitureActive => ActiveTool == PlanTool.Furniture;

    public void SetTool(PlanTool tool) => ActiveTool = tool;

    public void NotifyHistoryChanged(bool canUndo, bool canRedo)
    {
        CanUndo = canUndo;
        CanRedo = canRedo;
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    partial void OnActiveToolChanged(PlanTool value)
    {
        foreach (
            var p in new[]
            {
                nameof(ToolName),
                nameof(SelectActive),
                nameof(WallActive),
                nameof(DoorActive),
                nameof(WindowActive),
                nameof(FurnitureActive),
            }
        )
            OnPropertyChanged(p);
        ToolChanged?.Invoke(value);
    }

    partial void OnCatalogQueryChanged(string value)
    {
        OnPropertyChanged(nameof(CatalogResults));
        OnPropertyChanged(nameof(CatalogResultSummary));
    }

    partial void OnCatalogFamilyChanged(string value)
    {
        OnPropertyChanged(nameof(CatalogResults));
        OnPropertyChanged(nameof(CatalogResultSummary));
    }

    partial void OnSelectedFurnitureChanged(string value)
    {
        OnPropertyChanged(nameof(FurnitureModels));
        if (SelectedFurnitureModel?.Family != value)
            SelectedFurnitureModel = FurnitureModels.FirstOrDefault();
    }

    partial void OnSelectedFurnitureModelChanged(FurnitureSpec? value)
    {
        if (value is not null && value.Family != SelectedFurniture)
            SelectedFurniture = value.Family;
        OnPropertyChanged(nameof(FurnitureModelDetails));
    }
}
