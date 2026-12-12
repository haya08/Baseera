using Baseera.Core.MonitoringQueries.Abstracts;
using Baseera.Core.MonitoringQueries.Models;
using Baseera.Domain.Entities;
using Baseera.Domain.Enums;
using Baseera.Infrastructure.Options;
using Microsoft.Extensions.Options;
using Neo4j.Driver;

namespace Baseera.Infrastructure.MonitoringQueries;


public sealed class Neo4jMonitoringQueryRepository
    : IMonitoringQueryRepository
{
    private readonly IDriver _driver;
    private readonly Neo4jOptions _options;

    public Neo4jMonitoringQueryRepository(
        IDriver driver,
        IOptions<Neo4jOptions> options)
    {
        _driver = driver;
        _options = options.Value;
    }

    public async Task<BrandMonitoringContext?> GetBrandContextAsync(
            Guid brandId,
            CancellationToken cancellationToken = default)
    {
        const string query = """
        MATCH (brand:Entity:Brand {id: $brandId})

        CALL {
            WITH brand
            OPTIONAL MATCH (brand)-[:HAS_ALIAS]->(alias:Alias)
            RETURN collect(
                DISTINCT CASE
                    WHEN alias IS NULL THEN null
                    ELSE {
                        AliasId: alias.id,
                        Value: alias.value
                    }
                END
            ) AS aliases
        }

        CALL {
            WITH brand
            OPTIONAL MATCH (brand)-[r:HAS_PRODUCT|HAS_SERVICE]->(entity:Entity)
            RETURN collect(
                DISTINCT CASE
                    WHEN entity IS NULL THEN null
                    ELSE {
                        EntityId: entity.id,
                        Name: entity.name,
                        RelationshipType: type(r)
                    }
                END
            ) AS contextEntities
        }

        RETURN
            brand.id AS BrandId,
            brand.name AS BrandName,
            aliases AS Aliases,
            contextEntities AS ContextEntities
        """;

        await using var session = _driver.AsyncSession(
            o => o.WithDatabase(_options.Database));

        return await session.ExecuteReadAsync(async tx =>
        {
            var cursor = await tx.RunAsync(
                query,
                new
                {
                    // IDs are persisted as strings in the existing
                    // relationship persistence implementation.
                    brandId = brandId.ToString()
                });

            var record = await cursor.SingleOrDefaultAsync();

            if (record is null)
                return null;

            var context = new BrandMonitoringContext
            {
                BrandId = Guid.Parse(record["BrandId"].As<string>()),
                BrandName = record["BrandName"].As<string>()
            };

            var aliases =
                record["Aliases"].As<List<Dictionary<string, object>>>();

            foreach (var alias in aliases)
            {
                context.Aliases.Add(new MonitoringAlias
                {
                    AliasId = Guid.Parse(alias["AliasId"].ToString()!),
                    Value = alias["Value"].ToString()!
                });
            }

            var entities =
                record["ContextEntities"]
                    .As<List<Dictionary<string, object>>>();

            foreach (var entity in entities)
            {
                var relationshipType =
                    entity["RelationshipType"].ToString();

                var entityType = relationshipType switch
                {
                    "HAS_PRODUCT" => EntityType.Product,
                    "HAS_SERVICE" => EntityType.Service,
                    _ => throw new InvalidOperationException(
                        $"Unsupported relationship type: {relationshipType}")
                };

                context.ContextEntities.Add(
                    new MonitoringContextEntity
                    {
                        EntityId = Guid.Parse(
                            entity["EntityId"].ToString()!),

                        Name = entity["Name"].ToString()!,

                        Type = entityType
                    });
            }

            return context;
        });
    }

    public async Task AddRangeAsync(
        IReadOnlyCollection<MonitoringQuery> queries,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(queries);

        if (queries.Count == 0)
            return;

        const string query = """
            UNWIND $queries AS item

            MATCH (brand:Entity:Brand {id: item.brandId})

            MERGE (mq:MonitoringQuery {
                brandId: item.brandId,
                normalizedQueryText: item.normalizedQueryText,
                queryType: item.queryType
            })

            ON CREATE SET
                mq.id = item.id,
                mq.queryText = item.queryText,
                mq.status = item.status,
                mq.sourceEntityIds = item.sourceEntityIds,
                mq.createdAt = item.createdAt

            ON MATCH SET
                mq.sourceEntityIds = item.sourceEntityIds,
                mq.queryText = item.queryText,
                mq.updatedAt = item.updatedAt

            MERGE (brand)-[:HAS_MONITORING_QUERY]->(mq)
            """;

        var parameters = queries.Select(item => new
        {
            id = item.Id.ToString(),
            brandId = item.BrandId.ToString(),
            queryText = item.QueryText,
            normalizedQueryText = NormalizeQuery(item.QueryText),
            queryType = item.QueryType.ToString(),
            status = item.Status.ToString(),
            sourceEntityIds = item.SourceEntityIds
                .Select(id => id.ToString())
                .ToList(),
            createdAt = item.CreatedAt,
            updatedAt = item.CreatedAt
        }).ToList();

        await using var session = _driver.AsyncSession(
            o => o.WithDatabase(_options.Database));

        cancellationToken.ThrowIfCancellationRequested();

        await session.ExecuteWriteAsync(async tx =>
        {
            var cursor = await tx.RunAsync(
                query,
                new { queries = parameters });

            await cursor.ConsumeAsync();
        });
    }

    public async Task<IReadOnlyList<MonitoringQuery>> GetByBrandIdAsync(
        Guid brandId,
        CancellationToken cancellationToken = default)
    {
        if (brandId == Guid.Empty)
            throw new ArgumentException(
                "Brand ID cannot be empty.",
                nameof(brandId));

        const string query = """
        MATCH (brand:Entity:Brand {id: $brandId})
        OPTIONAL MATCH (brand)-[:HAS_MONITORING_QUERY]->(mq:MonitoringQuery)

        WITH mq
        WHERE mq IS NOT NULL

        RETURN
            mq.id AS Id,
            mq.brandId AS BrandId,
            mq.queryText AS QueryText,
            mq.queryType AS QueryType,
            mq.status AS Status,
            mq.sourceEntityIds AS SourceEntityIds,
            mq.createdAt AS CreatedAt

        ORDER BY CreatedAt DESC
        """;

        await using var session = _driver.AsyncSession(
            o => o.WithDatabase(_options.Database));

        cancellationToken.ThrowIfCancellationRequested();

        return await session.ExecuteReadAsync(async tx =>
        {
            var cursor = await tx.RunAsync(
                query,
                new { brandId = brandId.ToString() });

            var records = await cursor.ToListAsync();

            var monitoringQueries = new List<MonitoringQuery>();

            foreach (var record in records)
            {
                var sourceEntityIds =
                    record["SourceEntityIds"].As<List<string>>();

                monitoringQueries.Add(new MonitoringQuery
                {
                    Id = Guid.Parse(record["Id"].As<string>()),

                    BrandId = Guid.Parse(
                        record["BrandId"].As<string>()),

                    QueryText = record["QueryText"].As<string>(),

                    QueryType = Enum.Parse<MonitoringQueryType>(
                        record["QueryType"].As<string>()),

                    Status = Enum.Parse<MonitoringQueryStatus>(
                        record["Status"].As<string>()),

                    SourceEntityIds = sourceEntityIds
                        .Select(Guid.Parse)
                        .ToList(),

                    CreatedAt = record["CreatedAt"]
                        .As<ZonedDateTime>()
                        .ToDateTimeOffset()
                        .UtcDateTime
                });
            }

            return (IReadOnlyList<MonitoringQuery>)monitoringQueries;
        });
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
}

