namespace Baseera.Core.MonitoringQueries.Models;

public sealed class BrandMonitoringContext
{
    public Guid BrandId { get; set; }

    public string BrandName { get; set; } = string.Empty;

    public List<MonitoringAlias> Aliases { get; set; } = [];

    public List<MonitoringContextEntity> ContextEntities { get; set; } = [];
}
