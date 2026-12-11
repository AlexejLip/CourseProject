using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed class AddFurnitureCommand(FurnitureItem item) : IUndoableCommand
{
    public string Description => "Разместить мебель";

    public void Execute(PlanDocument d) => d.Furniture.Add(item);

    public void Undo(PlanDocument d) => d.Furniture.Remove(item);
}
