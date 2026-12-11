using System.Numerics;

namespace HomeBuilder.Domain;

public sealed record WallSegment(
    Guid Id,
    Vector2 Start,
    Vector2 End,
    float Thickness = 120,
    float Height = 2700,
    WallMaterial Material = WallMaterial.Plaster
)
{
    public float Length => Vector2.Distance(Start, End);
    public Vector2 Direction => Vector2.Normalize(End - Start);
}
