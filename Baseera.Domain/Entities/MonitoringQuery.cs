using Baseera.Domain.Enums;

namespace Baseera.Domain.Entities;

public sealed class MonitoringQuery
{
    public Guid Id { get; set; }

    public Guid BrandId { get; set; }

    public string QueryText { get; set; } = string.Empty;

    public MonitoringQueryType QueryType { get; set; }

    public MonitoringQueryStatus Status { get; set; }

    public List<Guid> SourceEntityIds { get; set; } = [];

    public DateTime CreatedAt { get; set; }
}
