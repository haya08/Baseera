using Baseera.Core.MonitoringQueries.Models;
using Baseera.Domain.Enums;
using Baseera.Service.MonitoringQueries;
using Xunit;

namespace Baseera.Infrastructure.Tests.BrandMonitoringTests;


public class MonitoringQueryGeneratorTests
{
    private readonly MonitoringQueryGenerator _generator = new();

    [Fact]
    public void Generate_WithBrandOnly_ReturnsOneDirectQuery()
    {
        // Arrange
        var context = CreateContext();

        // Act
        var result = _generator.Generate(context);

        // Assert
        var query = Assert.Single(result);

        Assert.Equal("PixelBox", query.QueryText);
        Assert.Equal(
            MonitoringQueryType.DirectBrandMention,
            query.QueryType);

        Assert.Equal(context.BrandId, query.BrandId);
        Assert.Contains(context.BrandId, query.SourceEntityIds);
    }

    [Fact]
    public void Generate_WithAliases_ReturnsDirectQueries()
    {
        // Arrange
        var context = CreateContext();

        context.Aliases =
        [
            new MonitoringAlias
            {
                AliasId = Guid.NewGuid(),
                Value = "Pixel Box"
            },
            new MonitoringAlias
            {
                AliasId = Guid.NewGuid(),
                Value = "PixelBox Egypt"
            }
        ];

        // Act
        var result = _generator.Generate(context);

        // Assert
        Assert.Equal(3, result.Count);

        Assert.Contains(result, q => q.QueryText == "PixelBox");
        Assert.Contains(result, q => q.QueryText == "Pixel Box");
        Assert.Contains(result, q => q.QueryText == "PixelBox Egypt");

        Assert.All(
            result,
            q => Assert.Equal(
                MonitoringQueryType.DirectBrandMention,
                q.QueryType));
    }

    [Fact]
    public void Generate_WithProductsAndServices_ReturnsContextQueries()
    {
        // Arrange
        var context = CreateContext();

        var productId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();

        context.ContextEntities =
        [
            new MonitoringContextEntity
            {
                EntityId = productId,
                Name = "Video Ads",
                Type = EntityType.Product
            },
            new MonitoringContextEntity
            {
                EntityId = serviceId,
                Name = "CGI Production",
                Type = EntityType.Service
            }
        ];

        // Act
        var result = _generator.Generate(context);

        // Assert
        Assert.Equal(3, result.Count);

        Assert.Contains(
            result,
            q => q.QueryText == "\"PixelBox\" \"Video Ads\"");

        Assert.Contains(
            result,
            q => q.QueryText == "\"PixelBox\" \"CGI Production\"");

        var contextQueries = result
            .Where(q => q.QueryType == MonitoringQueryType.BrandContext)
            .ToList();

        Assert.Equal(2, contextQueries.Count);

        Assert.All(
            contextQueries,
            q => Assert.Contains(context.BrandId, q.SourceEntityIds));
    }

    [Fact]
    public void Generate_WithUnsupportedEntityType_IgnoresEntity()
    {
        // Arrange
        var context = CreateContext();

        context.ContextEntities =
        [
            new MonitoringContextEntity
            {
                EntityId = Guid.NewGuid(),
                Name = "Marketing",
                Type = EntityType.Topic
            }
        ];

        // Act
        var result = _generator.Generate(context);

        // Assert
        Assert.Single(result);
    }

    [Fact]
    public void Generate_WithEmptyAlias_IgnoresAlias()
    {
        // Arrange
        var context = CreateContext();

        context.Aliases =
        [
            new MonitoringAlias
            {
                AliasId = Guid.NewGuid(),
                Value = " "
            }
        ];

        // Act
        var result = _generator.Generate(context);

        // Assert
        Assert.Single(result);
    }

    [Fact]
    public void Generate_WithDuplicateAliases_MergesSourceIds()
    {
        // Arrange
        var context = CreateContext();

        var firstAliasId = Guid.NewGuid();
        var secondAliasId = Guid.NewGuid();

        context.Aliases =
        [
            new MonitoringAlias
            {
                AliasId = firstAliasId,
                Value = "Pixel Box"
            },
            new MonitoringAlias
            {
                AliasId = secondAliasId,
                Value = " pixel   box "
            }
        ];

        // Act
        var result = _generator.Generate(context);

        // Assert
        Assert.Equal(2, result.Count);

        var aliasQuery = Assert.Single(
            result.Where(q => q.QueryText == "Pixel Box"));

        Assert.Contains(firstAliasId, aliasQuery.SourceEntityIds);
        Assert.Contains(secondAliasId, aliasQuery.SourceEntityIds);
    }

    [Fact]
    public void Generate_WithEmptyBrandName_ThrowsArgumentException()
    {
        // Arrange
        var context = CreateContext();
        context.BrandName = " ";

        // Act & Assert
        Assert.Throws<ArgumentException>(
            () => _generator.Generate(context));
    }

    private static BrandMonitoringContext CreateContext()
    {
        return new BrandMonitoringContext
        {
            BrandId = Guid.NewGuid(),
            BrandName = "PixelBox"
        };
    }
}

