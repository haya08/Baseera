using Baseera.Core.MonitoringQueries.Abstracts;
using Baseera.Core.MonitoringQueries.Models;
using Baseera.Domain.Entities;
using Baseera.Domain.Enums;

namespace Baseera.Service.MonitoringQueries;

public sealed class MonitoringQueryGenerator : IMonitoringQueryGenerator
{
    public IReadOnlyList<MonitoringQuery> Generate(
        BrandMonitoringContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.BrandId == Guid.Empty)
            throw new ArgumentException(
                "Brand ID cannot be empty.", nameof(context));

        if (string.IsNullOrWhiteSpace(context.BrandName))
            throw new ArgumentException(
                "Brand name cannot be empty.", nameof(context));

        var queries = new Dictionary<string, MonitoringQuery>(
            StringComparer.OrdinalIgnoreCase);

        var createdAt = DateTime.UtcNow;

        // Direct Brand Query
        AddQuery(
            queries,
            context.BrandId,
            context.BrandName,
            MonitoringQueryType.DirectBrandMention,
            [context.BrandId],
            createdAt);

        // Direct Alias Queries
        foreach (var alias in context.Aliases)
        {
            if (string.IsNullOrWhiteSpace(alias.Value))
                continue;

            AddQuery(
                queries,
                context.BrandId,
                alias.Value,
                MonitoringQueryType.DirectBrandMention,
                [context.BrandId, alias.AliasId],
                createdAt);
        }

        // Brand Context Queries
        foreach (var entity in context.ContextEntities)
        {
            if (string.IsNullOrWhiteSpace(entity.Name))
                continue;

            if (entity.Type is not EntityType.Product
                and not EntityType.Service)
                continue;

            var queryText =
                $"\"{EscapePhrase(context.BrandName)}\" " +
                $"\"{EscapePhrase(entity.Name)}\"";

            AddQuery(
                queries,
                context.BrandId,
                queryText,
                MonitoringQueryType.BrandContext,
                [context.BrandId, entity.EntityId],
                createdAt);
        }

        return queries.Values.ToList();
    }

    private static void AddQuery(
        Dictionary<string, MonitoringQuery> queries,
        Guid brandId,
        string queryText,
        MonitoringQueryType queryType,
        IEnumerable<Guid> sourceEntityIds,
        DateTime createdAt)
    {
        queryText = queryText.Trim();

        var key = $"{queryType}:{NormalizeQuery(queryText)}";

        var sourceIds = sourceEntityIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        if (queries.TryGetValue(key, out var existingQuery))
        {
            foreach (var sourceId in sourceIds)
            {
                if (!existingQuery.SourceEntityIds.Contains(sourceId))
                    existingQuery.SourceEntityIds.Add(sourceId);
            }

            return;
        }

        queries[key] = new MonitoringQuery
        {
            Id = Guid.NewGuid(),
            BrandId = brandId,
            QueryText = queryText,
            QueryType = queryType,
            Status = MonitoringQueryStatus.Active,
            SourceEntityIds = sourceIds,
            CreatedAt = createdAt
        };
    }

    private static string NormalizeQuery(string query)
    {
        return string.Join(
            ' ',
            query.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries))
            .ToLowerInvariant();
    }

    private static string EscapePhrase(string value)
    {
        return value.Replace("\"", "\\\"");
    }
}


