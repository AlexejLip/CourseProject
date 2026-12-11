using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed class CommandHistory
{
    private readonly Stack<IUndoableCommand> undo = new();
    private readonly Stack<IUndoableCommand> redo = new();

    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;

    public void Execute(PlanDocument document, IUndoableCommand command)
    {
        command.Execute(document);
        undo.Push(command);
        redo.Clear();
    }

    public void Undo(PlanDocument document)
    {
        if (!undo.TryPop(out var command))
            return;
        command.Undo(document);
        redo.Push(command);
    }

    public void Redo(PlanDocument document)
    {
        if (!redo.TryPop(out var command))
            return;
        command.Execute(document);
        undo.Push(command);
    }

    public void Clear()
    {
        undo.Clear();
        redo.Clear();
    }
}
