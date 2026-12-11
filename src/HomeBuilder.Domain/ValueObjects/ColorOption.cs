namespace HomeBuilder.Domain;

public sealed record ColorOption(string Name, string Hex)
{
    public override string ToString() => Name;

    public static bool IsValid(string? value) =>
        value is { Length: 7 } && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);
}
