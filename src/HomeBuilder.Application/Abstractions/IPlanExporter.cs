using HomeBuilder.Domain;

namespace HomeBuilder.Application.Abstractions;

public interface IPlanExporter
{
    string ExportSvg(PlanDocument plan);
}
