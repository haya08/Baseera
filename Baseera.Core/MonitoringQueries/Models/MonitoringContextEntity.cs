using Baseera.Domain.Enums;

namespace Baseera.Core.MonitoringQueries.Models;

public sealed class MonitoringContextEntity
{
    public Guid EntityId { get; set; }

    public string Name { get; set; } = string.Empty;

    public EntityType Type { get; set; }
}
