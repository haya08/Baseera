using Baseera.Core.MonitoringQueries.Abstracts;
using Baseera.Core.MonitoringQueries.Models;
using Baseera.Domain.Entities;

namespace Baseera.Service.MonitoringQueries;

public sealed class MonitoringQueryService : IMonitoringQueryService
{
    private readonly IMonitoringQueryGenerator _queryGenerator;
    private readonly IMonitoringQueryRepository _queryRepository;

    public MonitoringQueryService(
        IMonitoringQueryGenerator queryGenerator,
        IMonitoringQueryRepository queryRepository)
    {
        _queryGenerator = queryGenerator;
        _queryRepository = queryRepository;
    }

    public async Task<IReadOnlyList<MonitoringQuery>> GenerateAndSaveAsync(
        Guid brandId,
        CancellationToken cancellationToken = default)
    {
        if (brandId == Guid.Empty)
            throw new ArgumentException(
                "Brand ID cannot be empty.",
                nameof(brandId));

        // 1. Load Brand Monitoring Context
        var context = await _queryRepository.GetBrandContextAsync(
            brandId,
            cancellationToken);

        if (context is null)
            throw new InvalidOperationException(
                $"Brand with ID '{brandId}' was not found.");

        cancellationToken.ThrowIfCancellationRequested();

        // 2. Generate Monitoring Queries
        var queries = _queryGenerator.Generate(context);

        if (queries.Count == 0)
            return queries;

        // 3. Persist Generated Queries
        await _queryRepository.AddRangeAsync(
            queries,
            cancellationToken);

        return queries;
    }


    public async Task<IReadOnlyList<MonitoringQueryExecutionRequest>>
        GetExecutionRequestsAsync(
            Guid brandId,
            CancellationToken cancellationToken = default)
    {
        if (brandId == Guid.Empty)
            throw new ArgumentException(
                "Brand ID cannot be empty.",
                nameof(brandId));

        var queries = await _queryRepository.GetByBrandIdAsync(
            brandId,
            cancellationToken);

        return queries
            .Select(query => new MonitoringQueryExecutionRequest
            {
                QueryId = query.Id,
                BrandId = query.BrandId,
                QueryText = query.QueryText,
                QueryType = query.QueryType,
                Status = query.Status,
                SourceEntityIds = query.SourceEntityIds.ToList(),
                CreatedAt = query.CreatedAt
            })
            .ToList();
    }
}
