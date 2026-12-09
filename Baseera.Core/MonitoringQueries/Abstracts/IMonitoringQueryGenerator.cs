using Baseera.Core.MonitoringQueries.Models;
using Baseera.Domain.Entities;

namespace Baseera.Core.MonitoringQueries.Abstracts;

public interface IMonitoringQueryGenerator
{
    IReadOnlyList<MonitoringQuery> Generate(
        BrandMonitoringContext context);
}