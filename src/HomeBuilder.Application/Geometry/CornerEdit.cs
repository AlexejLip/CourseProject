using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed record CornerEdit(IReadOnlyList<WallSegment> Walls, IReadOnlyList<Opening> Openings);
