using HomeBuilder.Domain;

namespace HomeBuilder.Application.Abstractions;

public interface IPlanSerializer
{
    string Serialize(PlanDocument plan, bool includeView = true);
    PlanDocument Deserialize(string json);
    void CopyTo(PlanDocument source, PlanDocument target);
}
