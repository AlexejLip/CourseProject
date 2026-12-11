namespace HomeBuilder.Domain;

public sealed record FloorOption(string Id, string Name, string ColorHex, FloorPattern Pattern)
{
    public FloorFinish Finish => new(Name, ColorHex, Pattern);

    public override string ToString() => Name;
}
