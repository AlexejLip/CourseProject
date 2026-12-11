namespace HomeBuilder.Domain;

public interface IPlanRepository
{
    Task SaveAsync(PlanDocument plan, string path, CancellationToken cancellationToken = default);

    Task<PlanDocument> LoadAsync(string path, CancellationToken cancellationToken = default);
}
