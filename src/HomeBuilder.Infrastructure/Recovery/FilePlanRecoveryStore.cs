using HomeBuilder.Application.Abstractions;
using HomeBuilder.Infrastructure.Persistence;

namespace HomeBuilder.Infrastructure.Recovery;

public sealed class FilePlanRecoveryStore : IPlanRecoveryStore
{
    private readonly JsonPlanRepository repository = new();

    public string FilePath { get; }

    public FilePlanRecoveryStore(string? directory = null)
    {
        directory ??= Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HomeBuilder",
            "Recovery"
        );
        FilePath = Path.Combine(directory, "last-session.homebuilder.json");
    }

    public void Write(string state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        repository.SaveAtomic(FilePath, state);
    }
}
