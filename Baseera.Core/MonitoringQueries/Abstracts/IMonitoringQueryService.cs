using Baseera.Core.MonitoringQueries.Models;
using Baseera.Domain.Entities;

namespace Baseera.Core.MonitoringQueries.Abstracts;

public interface IMonitoringQueryService
{
    Task<IReadOnlyList<MonitoringQuery>> GenerateAndSaveAsync(
        Guid brandId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MonitoringQueryExecutionRequest>> GetExecutionRequestsAsync(
        Guid brandId,
        CancellationToken cancellationToken = default);
}
