namespace HomeBuilder.Domain;

public sealed record FloorFinish(string Name, string ColorHex, FloorPattern Pattern)
{
    public static FloorFinish Default { get; } =
        new("Дуб натуральный", "#D9BD94", FloorPattern.Planks);
}
