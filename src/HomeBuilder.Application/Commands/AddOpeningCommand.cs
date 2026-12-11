using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed class AddOpeningCommand(Opening opening) : IUndoableCommand
{
    public string Description => "Добавить проём";

    public void Execute(PlanDocument d) => d.Openings.Add(opening);

    public void Undo(PlanDocument d) => d.Openings.Remove(opening);
}
