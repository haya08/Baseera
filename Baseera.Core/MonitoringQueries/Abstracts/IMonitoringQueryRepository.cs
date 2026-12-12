using Baseera.Core.MonitoringQueries.Models;
using Baseera.Domain.Entities;

namespace Baseera.Core.MonitoringQueries.Abstracts;

public interface IMonitoringQueryRepository
{
    Task<BrandMonitoringContext?> GetBrandContextAsync(
        Guid brandId,
        CancellationToken cancellationToken = default);

    Task AddRangeAsync(
        IReadOnlyCollection<MonitoringQuery> queries,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MonitoringQuery>> GetByBrandIdAsync(
        Guid brandId,
        CancellationToken cancellationToken = default);
}