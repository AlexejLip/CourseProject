using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public static class PlanEditing
{
    public static void RefreshRooms(this PlanDocument document)
    {
        document.Rooms.Clear();
        document.Rooms.AddRange(RoomDetector.FindClosedRooms(document.Walls));
    }
}
