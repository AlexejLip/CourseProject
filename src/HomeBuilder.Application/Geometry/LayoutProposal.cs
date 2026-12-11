using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed record LayoutProposal(
    IReadOnlyList<FurnitureItem> Items,
    int Requested,
    string Explanation
);
