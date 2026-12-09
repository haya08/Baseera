namespace Baseera.Core.MonitoringQueries.Models;


public sealed class MonitoringAlias
{
    public Guid AliasId { get; set; }

    public string Value { get; set; } = string.Empty;
}
