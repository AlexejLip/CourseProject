namespace FloorPlan.Application;

public sealed class PlanRecoveryStore
{
    public string FilePath { get; }
    public PlanRecoveryStore(string? directory=null)
    {
        directory??=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Forma","Recovery");
        FilePath=Path.Combine(directory,"last-session.forma.json");
    }
    public void Write(string state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        PlanFiles.SaveAtomic(FilePath,state);
    }
}
