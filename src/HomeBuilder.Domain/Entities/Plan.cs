namespace HomeBuilder.Domain;

public sealed class PlanDocument
{
    public List<PlanLevel> Levels { get; } = [new()];
    private int activeLevelIndex;

    public int ActiveLevelIndex
    {
        get => activeLevelIndex;
        set
        {
            if (value < 0 || value >= Levels.Count)
                throw new ArgumentOutOfRangeException(nameof(value));
            activeLevelIndex = value;
        }
    }

    public PlanLevel ActiveLevel => Levels[activeLevelIndex];
    public List<WallSegment> Walls => ActiveLevel.Walls;
    public List<Opening> Openings => ActiveLevel.Openings;
    public List<FurnitureItem> Furniture => ActiveLevel.Furniture;
    public List<Room> Rooms => ActiveLevel.Rooms;
    public Dictionary<string, FloorFinish> Floors => ActiveLevel.Floors;

    public FloorFinish FloorFor(Room room) =>
        Floors.GetValueOrDefault(Room.Key(room), FloorFinish.Default);

    public PlanDocument LevelDocument(int index)
    {
        var result = new PlanDocument();
        result.Levels.Clear();
        result.Levels.Add(Levels[index]);
        return result;
    }
}
