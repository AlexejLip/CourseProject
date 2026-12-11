using System.Numerics;

namespace HomeBuilder.Rendering;

public sealed record SceneFace(
    IReadOnlyList<Vector3> Points,
    string Color,
    float Light = 1,
    int Layer = 1,
    Vector3? Normal = null,
    bool Detail = false
);
