using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed class AddWallCommand(WallSegment wall) : IUndoableCommand
{
    public string Description => "Добавить стену";

    public void Execute(PlanDocument d)
    {
        d.Walls.Add(wall);
        d.RefreshRooms();
    }

    public void Undo(PlanDocument d)
    {
        d.Walls.Remove(wall);
        d.RefreshRooms();
    }
}
