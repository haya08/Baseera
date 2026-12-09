using Baseera.Domain.Entities;
using Baseera.Domain.Enums;
using Baseera.Infrastructure.MonitoringQueries;
using Baseera.Infrastructure.Options;
using Baseera.Infrastructure.Tests.TestSetups;
using Neo4j.Driver;
using Xunit;

namespace Baseera.Infrastructure.Tests.BrandMonitoringTests;

public class Neo4jMonitoringQueryRepositoryTests : IAsyncLifetime
{
    private IDriver _driver = null!;
    private Neo4jMonitoringQueryRepository _repository = null!;
    private string _database = "neo4j";

    private readonly List<string> _createdNodeIds = [];

    public async Task InitializeAsync()
    {
        TestEnvironment.Load();

        _database =
            Environment.GetEnvironmentVariable("NEO4J_DATABASE")
            ?? "neo4j";

        _driver = await CreateNeo4jDriver.CreateDriverAsync();

        var options = Microsoft.Extensions.Options.Options.Create(
            new Neo4jOptions
            {
                Database = _database
            });

        _repository = new Neo4jMonitoringQueryRepository(
            _driver,
            options);
    }

    public async Task DisposeAsync()
    {
        if (_createdNodeIds.Count > 0)
        {
            await using var session = _driver.AsyncSession(
                o => o.WithDatabase(_database));

            await session.ExecuteWriteAsync(async tx =>
            {
                var cursor = await tx.RunAsync(
                    """
                    MATCH (n)
                    WHERE n.id IN $ids
                    DETACH DELETE n
                    """,
                    new { ids = _createdNodeIds });

                await cursor.ConsumeAsync();
            });
        }

        await _driver.DisposeAsync();
    }

    [Fact]
    public async Task AddRangeAsync_CreatesMonitoringQueryAndBrandRelationship()
    {
        // Arrange
        var brandId = Guid.NewGuid();
        var queryId = Guid.NewGuid();
        var sourceEntityId = Guid.NewGuid();

        await CreateBrandAsync(brandId);

        var monitoringQuery = CreateMonitoringQuery(
            queryId,
            brandId,
            [brandId, sourceEntityId]);

        // Act
        await _repository.AddRangeAsync([monitoringQuery]);

        // Assert
        await using var session = _driver.AsyncSession(
            o => o.WithDatabase(_database));

        var result = await session.ExecuteReadAsync(
            async tx =>
            {
                var cursor = await tx.RunAsync(
                    """
                    MATCH (brand:Entity:Brand {id: $brandId})
                          -[:HAS_MONITORING_QUERY]->
                          (mq:MonitoringQuery {brandId: $brandId})
                    RETURN
                        mq.id AS id,
                        mq.queryText AS queryText,
                        mq.normalizedQueryText AS normalizedQueryText,
                        mq.queryType AS queryType,
                        mq.status AS status,
                        mq.sourceEntityIds AS sourceEntityIds
                    """,
                    new { brandId = brandId.ToString() });

                return await cursor.SingleAsync();
            });

        Assert.Equal(queryId.ToString(), result["id"].As<string>());
        Assert.Equal(
            "\"PixelBox\" \"CGI Production\"",
            result["queryText"].As<string>());

        Assert.Equal(
            "\"pixelbox\" \"cgi production\"",
            result["normalizedQueryText"].As<string>());

        Assert.Equal(
            monitoringQuery.QueryType.ToString(),
            result["queryType"].As<string>());

        Assert.Equal(
            monitoringQuery.Status.ToString(),
            result["status"].As<string>());

        var sourceIds = result["sourceEntityIds"].As<List<string>>();

        Assert.Contains(brandId.ToString(), sourceIds);
        Assert.Contains(sourceEntityId.ToString(), sourceIds);
    }

    [Fact]
    public async Task AddRangeAsync_CalledTwice_DoesNotCreateDuplicates()
    {
        // Arrange
        var brandId = Guid.NewGuid();
        var queryId = Guid.NewGuid();

        await CreateBrandAsync(brandId);

        var monitoringQuery = CreateMonitoringQuery(
            queryId,
            brandId,
            [brandId]);

        // Act
        await _repository.AddRangeAsync([monitoringQuery]);
        await _repository.AddRangeAsync([monitoringQuery]);

        // Assert
        await using var session = _driver.AsyncSession(
            o => o.WithDatabase(_database));

        var count = await session.ExecuteReadAsync(
            async tx =>
            {
                var cursor = await tx.RunAsync(
                    """
                    MATCH (mq:MonitoringQuery {brandId: $brandId})
                    RETURN count(mq) AS count
                    """,
                    new { brandId = brandId.ToString() });

                var record = await cursor.SingleAsync();

                return record["count"].As<int>();
            });

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task AddRangeAsync_WithChangedSources_UpdatesExistingQuery()
    {
        // Arrange
        var brandId = Guid.NewGuid();
        var firstQueryId = Guid.NewGuid();
        var secondQueryId = Guid.NewGuid();

        var firstSourceId = Guid.NewGuid();
        var secondSourceId = Guid.NewGuid();

        await CreateBrandAsync(brandId);

        var firstQuery = CreateMonitoringQuery(
            firstQueryId,
            brandId,
            [brandId, firstSourceId]);

        var updatedQuery = CreateMonitoringQuery(
            secondQueryId,
            brandId,
            [brandId, secondSourceId]);

        // Act
        await _repository.AddRangeAsync([firstQuery]);
        await _repository.AddRangeAsync([updatedQuery]);

        // Assert
        await using var session = _driver.AsyncSession(
            o => o.WithDatabase(_database));

        var result = await session.ExecuteReadAsync(
            async tx =>
            {
                var cursor = await tx.RunAsync(
                    """
                    MATCH (mq:MonitoringQuery {brandId: $brandId})
                    RETURN
                        mq.id AS id,
                        mq.sourceEntityIds AS sourceEntityIds
                    """,
                    new { brandId = brandId.ToString() });

                return await cursor.SingleAsync();
            });

        // The existing node should retain its original ID.
        Assert.Equal(firstQueryId.ToString(), result["id"].As<string>());

        var sourceIds =
            result["sourceEntityIds"].As<List<string>>();

        Assert.Contains(brandId.ToString(), sourceIds);
        Assert.Contains(secondSourceId.ToString(), sourceIds);
        Assert.DoesNotContain(firstSourceId.ToString(), sourceIds);
    }

    private async Task CreateBrandAsync(Guid brandId)
    {
        var id = brandId.ToString();
        _createdNodeIds.Add(id);

        await using var session = _driver.AsyncSession(
            o => o.WithDatabase(_database));

        await session.ExecuteWriteAsync(async tx =>
        {
            var cursor = await tx.RunAsync(
                """
                CREATE (brand:Entity:Brand {
                    id: $id,
                    name: 'PixelBox',
                    normalizedName: 'pixelbox'
                })
                """,
                new { id });

            await cursor.ConsumeAsync();
        });
    }

    private static MonitoringQuery CreateMonitoringQuery(
        Guid queryId,
        Guid brandId,
        List<Guid> sourceEntityIds)
    {
        return new MonitoringQuery
        {
            Id = queryId,
            BrandId = brandId,
            QueryText = "\"PixelBox\" \"CGI Production\"",
            QueryType = MonitoringQueryType.BrandContext,
            Status = MonitoringQueryStatus.Active,
            SourceEntityIds = sourceEntityIds,
            CreatedAt = DateTime.UtcNow
        };
    }
}
