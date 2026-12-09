using Baseera.Domain.Enums;
using Baseera.Infrastructure.MonitoringQueries;
using Baseera.Infrastructure.Options;
using Baseera.Infrastructure.Tests.TestSetups;
using Neo4j.Driver;
using Xunit;

namespace Baseera.Infrastructure.Tests.BrandMonitoringTests;

public class Neo4jKnowledgeRepositoryMonitoringTests : IAsyncLifetime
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

        var options =
            Microsoft.Extensions.Options.Options.Create(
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
        try
        {
            await CleanupAsync();
        }
        finally
        {
            await _driver.DisposeAsync();
        }
    }

    [Fact]
    public async Task GetBrandContext_WithAllRelatedData_ReturnsCompleteContext()
    {
        // Arrange
        var brandId = Guid.NewGuid();
        var aliasId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();

        await SeedBrandAsync(brandId, "PixelBox");

        await SeedAliasAsync(
            brandId,
            aliasId,
            "Pixel Box");

        await SeedRelatedEntityAsync(
            brandId,
            productId,
            "Product A",
            "HAS_PRODUCT",
            "Product");

        await SeedRelatedEntityAsync(
            brandId,
            serviceId,
            "CGI Advertising",
            "HAS_SERVICE",
            "Service");

        // Act
        var result =
            await _repository.GetBrandContextAsync(brandId);

        // Assert
        Assert.NotNull(result);

        Assert.Equal(brandId, result.BrandId);
        Assert.Equal("PixelBox", result.BrandName);

        var alias = Assert.Single(result.Aliases);

        Assert.Equal(aliasId, alias.AliasId);
        Assert.Equal("Pixel Box", alias.Value);

        Assert.Equal(2, result.ContextEntities.Count);

        Assert.Contains(result.ContextEntities, entity =>
            entity.EntityId == productId &&
            entity.Name == "Product A" &&
            entity.Type == EntityType.Product);

        Assert.Contains(result.ContextEntities, entity =>
            entity.EntityId == serviceId &&
            entity.Name == "CGI Advertising" &&
            entity.Type == EntityType.Service);
    }

    [Fact]
    public async Task GetBrandContext_WithoutAliases_ReturnsEmptyAliases()
    {
        // Arrange
        var brandId = Guid.NewGuid();

        await SeedBrandAsync(brandId, "PixelBox");

        // Act
        var result =
            await _repository.GetBrandContextAsync(brandId);

        // Assert
        Assert.NotNull(result);

        Assert.Equal(brandId, result.BrandId);
        Assert.Equal("PixelBox", result.BrandName);

        Assert.Empty(result.Aliases);
    }

    [Fact]
    public async Task GetBrandContext_WithoutProductsAndServices_ReturnsEmptyContextEntities()
    {
        // Arrange
        var brandId = Guid.NewGuid();

        await SeedBrandAsync(brandId, "PixelBox");

        await SeedAliasAsync(
            brandId,
            Guid.NewGuid(),
            "Pixel Box");

        // Act
        var result =
            await _repository.GetBrandContextAsync(brandId);

        // Assert
        Assert.NotNull(result);

        Assert.Single(result.Aliases);
        Assert.Empty(result.ContextEntities);
    }

    [Fact]
    public async Task GetBrandContext_WhenBrandDoesNotExist_ReturnsNull()
    {
        // Arrange
        var brandId = Guid.NewGuid();

        // Act
        var result =
            await _repository.GetBrandContextAsync(brandId);

        // Assert
        Assert.Null(result);
    }

    // -----------------------------
    // Seed Helpers
    // -----------------------------

    private async Task SeedBrandAsync(
        Guid brandId,
        string name)
    {
        await ExecuteWriteAsync(
            """
            CREATE (brand:Entity:Brand {
                id: $id,
                name: $name,
                normalizedName: $normalizedName,
                createdAt: datetime(),
                updatedAt: datetime()
            })
            """,
            new
            {
                id = brandId.ToString(),
                name,
                normalizedName = name.ToLowerInvariant()
            });

        _createdNodeIds.Add(brandId.ToString());
    }

    private async Task SeedAliasAsync(
        Guid brandId,
        Guid aliasId,
        string value)
    {
        await ExecuteWriteAsync(
            """
            MATCH (brand:Entity:Brand {id: $brandId})

            CREATE (alias:Alias {
                id: $aliasId,
                entityId: $brandId,
                value: $value,
                normalizedValue: $normalizedValue,
                createdAt: datetime(),
                updatedAt: datetime()
            })

            CREATE (brand)-[:HAS_ALIAS]->(alias)
            """,
            new
            {
                brandId = brandId.ToString(),
                aliasId = aliasId.ToString(),
                value,
                normalizedValue = value.ToLowerInvariant()
            });

        _createdNodeIds.Add(aliasId.ToString());
    }

    private async Task SeedRelatedEntityAsync(
        Guid brandId,
        Guid entityId,
        string name,
        string relationshipType,
        string label)
    {
        var entityLabel = label switch
        {
            "Product" => "Product",
            "Service" => "Service",
            _ => throw new ArgumentException(
                "Unsupported entity label.",
                nameof(label))
        };

        var relationship = relationshipType switch
        {
            "HAS_PRODUCT" => "HAS_PRODUCT",
            "HAS_SERVICE" => "HAS_SERVICE",
            _ => throw new ArgumentException(
                "Unsupported relationship type.",
                nameof(relationshipType))
        };

        var query = $$"""
            MATCH (brand:Entity:Brand {id: $brandId})

            CREATE (entity:Entity:{{entityLabel}} {
                id: $entityId,
                name: $name,
                normalizedName: $normalizedName,
                createdAt: datetime(),
                updatedAt: datetime()
            })

            CREATE (brand)-[:{{relationship}}]->(entity)
            """;

        await ExecuteWriteAsync(
            query,
            new
            {
                brandId = brandId.ToString(),
                entityId = entityId.ToString(),
                name,
                normalizedName = name.ToLowerInvariant()
            });

        _createdNodeIds.Add(entityId.ToString());
    }

    // -----------------------------
    // Database Helpers
    // -----------------------------

    private async Task ExecuteWriteAsync(
        string query,
        object parameters)
    {
        await using var session = _driver.AsyncSession(
            o => o.WithDatabase(_database));

        await session.ExecuteWriteAsync(async tx =>
        {
            await tx.RunAsync(query, parameters);
            return true;
        });
    }

    private async Task CleanupAsync()
    {
        if (_createdNodeIds.Count == 0)
            return;

        await using var session = _driver.AsyncSession(
            o => o.WithDatabase(_database));

        await session.ExecuteWriteAsync(async tx =>
        {
            await tx.RunAsync(
                """
                MATCH (n)
                WHERE n.id IN $ids
                DETACH DELETE n
                """,
                new
                {
                    ids = _createdNodeIds
                });

            return true;
        });

        _createdNodeIds.Clear();
    }
}

