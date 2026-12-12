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


    [Fact]
    public async Task GetByBrandIdAsync_ReturnsQueriesForBrand()
    {
        // Arrange
        var brandId = Guid.NewGuid();
        await CreateBrandAsync(brandId);

        var firstQuery = CreateMonitoringQuery(
            brandId,
            "PixelBox",
            MonitoringQueryType.DirectBrandMention,
            MonitoringQueryStatus.Active);

        var secondQuery = CreateMonitoringQuery(
            brandId,
            "\"PixelBox\" \"CGI Production\"",
            MonitoringQueryType.BrandContext,
            MonitoringQueryStatus.Active);

        await _repository.AddRangeAsync(
            [firstQuery, secondQuery]);

        // Act
        var result = await _repository.GetByBrandIdAsync(brandId);

        // Assert
        Assert.Equal(2, result.Count);

        Assert.Contains(result, q =>
            q.Id == firstQuery.Id &&
            q.QueryText == firstQuery.QueryText);

        Assert.Contains(result, q =>
            q.Id == secondQuery.Id &&
            q.QueryText == secondQuery.QueryText);
    }

    [Fact]
    public async Task GetByBrandIdAsync_ReturnsAllStatuses()
    {
        // Arrange
        var brandId = Guid.NewGuid();
        await CreateBrandAsync(brandId);

        var queries = new[]
        {
        CreateMonitoringQuery(
            brandId,
            "PixelBox",
            MonitoringQueryType.DirectBrandMention,
            MonitoringQueryStatus.Active),

        CreateMonitoringQuery(
            brandId,
            "Pixel Box",
            MonitoringQueryType.DirectBrandMention,
            MonitoringQueryStatus.Paused),

        CreateMonitoringQuery(
            brandId,
            "\"PixelBox\" \"3D Animation\"",
            MonitoringQueryType.BrandContext,
            MonitoringQueryStatus.Inactive)
    };

        await _repository.AddRangeAsync(queries);

        // Act
        var result = await _repository.GetByBrandIdAsync(brandId);

        // Assert
        Assert.Equal(3, result.Count);

        Assert.Contains(result, q =>
            q.Status == MonitoringQueryStatus.Active);

        Assert.Contains(result, q =>
            q.Status == MonitoringQueryStatus.Paused);

        Assert.Contains(result, q =>
            q.Status == MonitoringQueryStatus.Inactive);
    }

    [Fact]
    public async Task GetByBrandIdAsync_ReturnsEmpty_WhenNoQueriesExist()
    {
        // Arrange
        var brandId = Guid.NewGuid();
        await CreateBrandAsync(brandId);

        // Act
        var result = await _repository.GetByBrandIdAsync(brandId);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetByBrandIdAsync_WithEmptyBrandId_ThrowsArgumentException()
    {
        // Arrange
        var brandId = Guid.Empty;

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => _repository.GetByBrandIdAsync(brandId));
    }

    [Fact]
    public async Task GetByBrandIdAsync_DoesNotReturnOtherBrandsQueries()
    {
        // Arrange
        var firstBrandId = Guid.NewGuid();
        var secondBrandId = Guid.NewGuid();

        await CreateBrandAsync(firstBrandId);
        await CreateBrandAsync(secondBrandId);

        var firstQuery = CreateMonitoringQuery(
            firstBrandId,
            "PixelBox",
            MonitoringQueryType.DirectBrandMention,
            MonitoringQueryStatus.Active);

        var secondQuery = CreateMonitoringQuery(
            secondBrandId,
            "AnotherBrand",
            MonitoringQueryType.DirectBrandMention,
            MonitoringQueryStatus.Active);

        await _repository.AddRangeAsync(
            [firstQuery, secondQuery]);

        // Act
        var result = await _repository.GetByBrandIdAsync(firstBrandId);

        // Assert
        var query = Assert.Single(result);

        Assert.Equal(firstQuery.Id, query.Id);
        Assert.Equal(firstBrandId, query.BrandId);
        Assert.DoesNotContain(result, q => q.Id == secondQuery.Id);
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


    private static MonitoringQuery CreateMonitoringQuery(
        Guid brandId,
        string queryText,
        MonitoringQueryType queryType,
        MonitoringQueryStatus status)
    {
        return new MonitoringQuery
        {
            Id = Guid.NewGuid(),
            BrandId = brandId,
            QueryText = queryText,
            QueryType = queryType,
            Status = status,
            SourceEntityIds = [brandId, Guid.NewGuid()],
            CreatedAt = DateTime.UtcNow
        };
    }

}
