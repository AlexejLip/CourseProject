using HomeBuilder.Domain;

namespace HomeBuilder.Application;

public sealed class PlanDocumentService
{
    public PlanDocument Document { get; } = new();
    public CommandHistory History { get; } = new();

    public void Execute(IUndoableCommand command) => History.Execute(Document, command);

    public void Undo() => History.Undo(Document);

    public void Redo() => History.Redo(Document);

    public void ActivateLevel(int index) => Document.ActiveLevelIndex = index;

    public void Replace(PlanDocument document)
    {
        Document.Levels.Clear();
        Document.Levels.AddRange(document.Levels);
        Document.ActiveLevelIndex = document.ActiveLevelIndex;
        History.Clear();
    }
}
