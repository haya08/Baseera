using Baseera.Domain.Enums;

namespace Baseera.Core.MonitoringQueries.Models;


public sealed class MonitoringQueryExecutionRequest
{
    public Guid QueryId { get; set; }

    public Guid BrandId { get; set; }

    public string QueryText { get; set; } = string.Empty;

    public MonitoringQueryType QueryType { get; set; }

    public MonitoringQueryStatus Status { get; set; }

    public IReadOnlyList<Guid> SourceEntityIds { get; set; } = [];

    public DateTime CreatedAt { get; set; }
}

