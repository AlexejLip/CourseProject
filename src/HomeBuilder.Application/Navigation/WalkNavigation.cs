using System.Numerics;
using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed class WalkNavigation
{
    public const float Radius = 180;
    public const float NearPlane = GeometryMath.NearPlane;
    private const float BodyHeight = 1900;
    private readonly PlanDocument level;
    private readonly List<(Vector2 A, Vector2 B, float HalfWidth)> barriers = [];
    private readonly List<IReadOnlyList<Vector2>> obstacles = [];
    public Vector2 Position { get; private set; }
    public float Yaw { get; private set; }
    public float Pitch { get; private set; } = -.08f;
    public Vector3 Eye => new(Position, 1600);
    public Vector2 Forward => new(MathF.Sin(Yaw), MathF.Cos(Yaw));
    public int RoomIndex =>
        level.Rooms.FindIndex(r => GeometryMath.ContainsPoint(Position, r.Boundary));

    public WalkNavigation(PlanDocument document)
    {
        level = document.LevelDocument(document.ActiveLevelIndex);
        if (level.Rooms.Count == 0)
            level.RefreshRooms();
        foreach (var wall in level.Walls)
        {
            float cursor = 0;
            foreach (
                var door in level
                    .Openings.OfType<Door>()
                    .Where(o => o.WallId == wall.Id && o.Height >= BodyHeight + 45)
                    .OrderBy(o => o.Offset)
            )
            {
                AddBarrier(cursor, door.Offset + 40);
                cursor = door.Offset + door.Width - 40;
            }
            AddBarrier(cursor, wall.Length);
            void AddBarrier(float start, float end)
            {
                if (end > start)
                    barriers.Add(
                        (
                            wall.Start + wall.Direction * start,
                            wall.Start + wall.Direction * end,
                            wall.Thickness / 2
                        )
                    );
            }
        }
        foreach (var furniture in level.Furniture)
            if (!furniture.CatalogId.StartsWith("rug") && furniture.Height > 70)
                obstacles.Add(furniture.Footprint);
    }

    public bool CanStand(Vector2 point)
    {
        if (
            !float.IsFinite(point.X)
            || !float.IsFinite(point.Y)
            || !level.Rooms.Any(r => GeometryMath.ContainsPoint(point, r.Boundary))
        )
            return false;
        foreach (var barrier in barriers)
            if (
                GeometryMath.DistanceToSegment(point, barrier.A, barrier.B)
                < Radius + barrier.HalfWidth
            )
                return false;
        foreach (var polygon in obstacles)
        {
            if (GeometryMath.ContainsPoint(point, polygon))
                return false;
            for (var i = 0; i < polygon.Count; i++)
                if (
                    GeometryMath.DistanceToSegment(
                        point,
                        polygon[i],
                        polygon[(i + 1) % polygon.Count]
                    ) < Radius
                )
                    return false;
        }
        return true;
    }

    public bool EnterRoom(int index)
    {
        if (index < 0 || index >= level.Rooms.Count)
            return false;
        var room = level.Rooms[index];
        var (min, max) = room.Bounds;
        var center = (min + max) / 2;
        Vector2? best = null;
        var bestScore = float.PositiveInfinity;
        Consider(center);
        for (var y = 0; y < 32; y++)
        for (var x = 0; x < 32; x++)
            Consider(min + new Vector2((x + .5f) / 32, (y + .5f) / 32) * (max - min));
        if (best is null)
            return false;
        Position = best.Value;
        var target =
            level
                .Furniture.FirstOrDefault(f =>
                    !f.CatalogId.StartsWith("rug")
                    && GeometryMath.ContainsPoint(f.Position, room.Boundary)
                )
                ?.Position ?? center;
        var direction = target - Position;
        Yaw = direction.LengthSquared() > 1 ? MathF.Atan2(direction.X, direction.Y) : MathF.PI;
        Pitch = -.08f;
        return true;

        void Consider(Vector2 candidate)
        {
            var score = Vector2.DistanceSquared(candidate, center);
            if (
                score >= bestScore
                || !GeometryMath.ContainsPoint(candidate, room.Boundary)
                || !CanStand(candidate)
            )
                return;
            best = candidate;
            bestScore = score;
        }
    }

    public bool Teleport(Vector2 point)
    {
        if (!CanStand(point))
            return false;
        Position = point;
        return true;
    }

    public void Look(float horizontal, float vertical)
    {
        Yaw = MathF.IEEERemainder(Yaw + horizontal, MathF.Tau);
        Pitch = Math.Clamp(Pitch + vertical, -1.3f, 1.3f);
    }

    public bool Move(float forward, float sideways, float seconds, bool fast = false)
    {
        var input = new Vector2(sideways, forward);
        if (input.LengthSquared() < .0001f || !float.IsFinite(seconds) || seconds <= 0)
            return false;
        if (input.LengthSquared() > 1)
            input = Vector2.Normalize(input);
        var right = new Vector2(Forward.Y, -Forward.X);
        var delta =
            (Forward * input.Y + right * input.X) * (fast ? 2800 : 1500) * Math.Min(seconds, .1f);
        var steps = Math.Max(1, (int)MathF.Ceiling(delta.Length() / 45));
        var step = delta / steps;
        var previous = Position;
        for (var i = 0; i < steps; i++)
        {
            if (CanStand(Position + step))
                Position += step;
            else
            {
                var x = Position + new Vector2(step.X, 0);
                if (CanStand(x))
                    Position = x;
                var y = Position + new Vector2(0, step.Y);
                if (CanStand(y))
                    Position = y;
            }
        }
        return Vector2.DistanceSquared(previous, Position) > .001f;
    }
}
