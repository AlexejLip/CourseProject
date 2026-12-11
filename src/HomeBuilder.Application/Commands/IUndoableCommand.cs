using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public interface IUndoableCommand
{
    string Description { get; }
    void Execute(PlanDocument document);
    void Undo(PlanDocument document);
}
