namespace HomeBuilder.Domain;

public sealed class PlanLevel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Этаж 1";
    public float StoreyHeight { get; set; } = 3000;
    public List<WallSegment> Walls { get; } = [];
    public List<Opening> Openings { get; } = [];
    public List<FurnitureItem> Furniture { get; } = [];
    public List<Room> Rooms { get; } = [];
    public Dictionary<string, FloorFinish> Floors { get; } = new(StringComparer.Ordinal);
}
