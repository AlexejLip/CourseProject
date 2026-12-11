namespace HomeBuilder.Application.Abstractions;

public interface IPlanRecoveryStore
{
    string FilePath { get; }

    void Write(string state);
}
