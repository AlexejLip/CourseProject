using System.Numerics;
using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed class MoveFurnitureCommand(FurnitureItem item, Vector2 before, Vector2 after)
    : IUndoableCommand
{
    public string Description => "Переместить мебель";

    public void Execute(PlanDocument d) => item.Position = after;

    public void Undo(PlanDocument d) => item.Position = before;
}
