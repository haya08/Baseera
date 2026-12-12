using Baseera.Core.MonitoringQueries.Abstracts;
using Baseera.Domain.Entities;
using Baseera.Domain.Enums;
using Baseera.Service.MonitoringQueries;
using Moq;

namespace Baseera.Service.Tests.BrandMonitoringTests;

public class MonitoringQueryServiceTests
{
    private readonly Mock<IMonitoringQueryGenerator> _queryGeneratorMock;
    private readonly Mock<IMonitoringQueryRepository> _queryRepositoryMock;

    private readonly MonitoringQueryService _sut;

    public MonitoringQueryServiceTests()
    {
        _queryGeneratorMock = new Mock<IMonitoringQueryGenerator>();
        _queryRepositoryMock = new Mock<IMonitoringQueryRepository>();

        _sut = new MonitoringQueryService(
            _queryGeneratorMock.Object,
            _queryRepositoryMock.Object);
    }

    [Fact]
    public async Task GetExecutionRequestsAsync_ReturnsMappedExecutionRequests()
    {
        // Arrange
        var brandId = Guid.NewGuid();

        var queries = new List<MonitoringQuery>
        {
            new()
            {
                Id = Guid.NewGuid(),
                BrandId = brandId,
                QueryText = "PixelBox",
                QueryType = MonitoringQueryType.DirectBrandMention,
                Status = MonitoringQueryStatus.Active,
                SourceEntityIds = [Guid.NewGuid(), Guid.NewGuid()],
                CreatedAt = DateTime.UtcNow
            },
            new()
            {
                Id = Guid.NewGuid(),
                BrandId = brandId,
                QueryText = "\"PixelBox\" \"CGI Production\"",
                QueryType = MonitoringQueryType.BrandContext,
                Status = MonitoringQueryStatus.Paused,
                SourceEntityIds = [Guid.NewGuid()],
                CreatedAt = DateTime.UtcNow
            }
        };

        _queryRepositoryMock
            .Setup(x => x.GetByBrandIdAsync(
                brandId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(queries);

        // Act
        var result = await _sut.GetExecutionRequestsAsync(brandId);

        // Assert
        Assert.Equal(2, result.Count);

        var first = result[0];

        Assert.Equal(queries[0].Id, first.QueryId);
        Assert.Equal(queries[0].BrandId, first.BrandId);
        Assert.Equal(queries[0].QueryText, first.QueryText);
        Assert.Equal(queries[0].QueryType, first.QueryType);
        Assert.Equal(queries[0].Status, first.Status);
        Assert.Equal(queries[0].SourceEntityIds, first.SourceEntityIds);
        Assert.Equal(queries[0].CreatedAt, first.CreatedAt);

        var second = result[1];

        Assert.Equal(queries[1].Id, second.QueryId);
        Assert.Equal(queries[1].QueryText, second.QueryText);
        Assert.Equal(queries[1].QueryType, second.QueryType);
        Assert.Equal(queries[1].Status, second.Status);
        Assert.Equal(queries[1].SourceEntityIds, second.SourceEntityIds);
    }

    [Fact]
    public async Task GetExecutionRequestsAsync_ReturnsEmptyList_WhenNoQueriesExist()
    {
        // Arrange
        var brandId = Guid.NewGuid();

        _queryRepositoryMock
            .Setup(x => x.GetByBrandIdAsync(
                brandId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitoringQuery>());

        // Act
        var result = await _sut.GetExecutionRequestsAsync(brandId);

        // Assert
        Assert.Empty(result);

        _queryRepositoryMock.Verify(
            x => x.GetByBrandIdAsync(
                brandId,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetExecutionRequestsAsync_WithEmptyBrandId_ThrowsArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.GetExecutionRequestsAsync(Guid.Empty));

        _queryRepositoryMock.Verify(
            x => x.GetByBrandIdAsync(
                It.IsAny<Guid>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetExecutionRequestsAsync_PassesCancellationTokenToRepository()
    {
        // Arrange
        var brandId = Guid.NewGuid();

        using var cts = new CancellationTokenSource();

        _queryRepositoryMock
            .Setup(x => x.GetByBrandIdAsync(
                brandId,
                cts.Token))
            .ReturnsAsync(new List<MonitoringQuery>());

        // Act
        await _sut.GetExecutionRequestsAsync(brandId, cts.Token);

        // Assert
        _queryRepositoryMock.Verify(
            x => x.GetByBrandIdAsync(
                brandId,
                cts.Token),
            Times.Once);
    }

    [Fact]
    public async Task GetExecutionRequestsAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        // Arrange
        var brandId = Guid.NewGuid();

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        _queryRepositoryMock
            .Setup(x => x.GetByBrandIdAsync(
                brandId,
                cts.Token))
            .Returns(Task.FromCanceled<IReadOnlyList<MonitoringQuery>>(
                cts.Token));

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _sut.GetExecutionRequestsAsync(brandId, cts.Token));
    }



    //[Fact]
    //public async Task GenerateAndSaveAsync_WithValidBrand_GeneratesAndSavesQueries()
    //{
    //    // Arrange
    //    var brandId = Guid.NewGuid();

    //    var context = new BrandMonitoringContext
    //    {
    //        BrandId = brandId,
    //        BrandName = "PixelBox"
    //    };

    //    IReadOnlyList<MonitoringQuery> generatedQueries =
    //    [
    //        new MonitoringQuery
    //        {
    //            Id = Guid.NewGuid(),
    //            BrandId = brandId,
    //            QueryText = "PixelBox",
    //            QueryType = MonitoringQueryType.DirectBrandMention,
    //            Status = MonitoringQueryStatus.Active
    //        },
    //        new MonitoringQuery
    //        {
    //            Id = Guid.NewGuid(),
    //            BrandId = brandId,
    //            QueryText = "\"PixelBox\" \"CGI Production\"",
    //            QueryType = MonitoringQueryType.BrandContext,
    //            Status = MonitoringQueryStatus.Active
    //        }
    //    ];

    //    _contextProviderMock
    //        .Setup(x => x.GetAsync(brandId, It.IsAny<CancellationToken>()))
    //        .ReturnsAsync(context);

    //    _queryGeneratorMock
    //        .Setup(x => x.Generate(context))
    //        .Returns(generatedQueries);

    //    _queryRepositoryMock
    //        .Setup(x => x.AddRangeAsync(
    //            generatedQueries,
    //            It.IsAny<CancellationToken>()))
    //        .Returns(Task.CompletedTask);

    //    // Act
    //    var result = await _sut.GenerateAndSaveAsync(brandId);

    //    // Assert
    //    Assert.Equal(generatedQueries.Count, result.Count);
    //    Assert.Equal(generatedQueries, result);

    //    _contextProviderMock.Verify(
    //        x => x.GetAsync(brandId, It.IsAny<CancellationToken>()),
    //        Times.Once);

    //    _queryGeneratorMock.Verify(
    //        x => x.Generate(context),
    //        Times.Once);

    //    _queryRepositoryMock.Verify(
    //        x => x.AddRangeAsync(
    //            generatedQueries,
    //            It.IsAny<CancellationToken>()),
    //        Times.Once);
    //}


    //[Fact]
    //public async Task GenerateAndSaveAsync_WhenNoQueriesGenerated_DoesNotSave()
    //{
    //    // Arrange
    //    var brandId = Guid.NewGuid();

    //    var context = new BrandMonitoringContext
    //    {
    //        BrandId = brandId,
    //        BrandName = "PixelBox"
    //    };

    //    IReadOnlyList<MonitoringQuery> emptyQueries =
    //        Array.Empty<MonitoringQuery>();

    //    _contextProviderMock
    //        .Setup(x => x.GetAsync(brandId, It.IsAny<CancellationToken>()))
    //        .ReturnsAsync(context);

    //    _queryGeneratorMock
    //        .Setup(x => x.Generate(context))
    //        .Returns(emptyQueries);

    //    // Act
    //    var result = await _sut.GenerateAndSaveAsync(brandId);

    //    // Assert
    //    Assert.Empty(result);

    //    _queryRepositoryMock.Verify(
    //        x => x.AddRangeAsync(
    //            It.IsAny<IReadOnlyCollection<MonitoringQuery>>(),
    //            It.IsAny<CancellationToken>()),
    //        Times.Never);
    //}

    //[Fact]
    //public async Task GenerateAndSaveAsync_WhenBrandDoesNotExist_ThrowsInvalidOperationException()
    //{
    //    // Arrange
    //    var brandId = Guid.NewGuid();

    //    _contextProviderMock
    //        .Setup(x => x.GetAsync(brandId, It.IsAny<CancellationToken>()))
    //        .ReturnsAsync((BrandMonitoringContext?)null);

    //    // Act
    //    var exception = await Assert.ThrowsAsync<InvalidOperationException>(
    //        () => _sut.GenerateAndSaveAsync(brandId));

    //    // Assert
    //    Assert.Contains(brandId.ToString(), exception.Message);

    //    _queryGeneratorMock.Verify(
    //        x => x.Generate(It.IsAny<BrandMonitoringContext>()),
    //        Times.Never);

    //    _queryRepositoryMock.Verify(
    //        x => x.AddRangeAsync(
    //            It.IsAny<IReadOnlyCollection<MonitoringQuery>>(),
    //            It.IsAny<CancellationToken>()),
    //        Times.Never);
    //}

    //[Fact]
    //public async Task GenerateAndSaveAsync_WithEmptyBrandId_ThrowsArgumentException()
    //{
    //    // Arrange
    //    var brandId = Guid.Empty;

    //    // Act
    //    await Assert.ThrowsAsync<ArgumentException>(
    //        () => _sut.GenerateAndSaveAsync(brandId));

    //    // Assert
    //    _contextProviderMock.Verify(
    //        x => x.GetAsync(
    //            It.IsAny<Guid>(),
    //            It.IsAny<CancellationToken>()),
    //        Times.Never);

    //    _queryGeneratorMock.Verify(
    //        x => x.Generate(It.IsAny<BrandMonitoringContext>()),
    //        Times.Never);

    //    _queryRepositoryMock.Verify(
    //        x => x.AddRangeAsync(
    //            It.IsAny<IReadOnlyCollection<MonitoringQuery>>(),
    //            It.IsAny<CancellationToken>()),
    //        Times.Never);
    //}

    //[Fact]
    //public async Task GenerateAndSaveAsync_WhenCancellationRequested_ThrowsOperationCanceledException()
    //{
    //    // Arrange
    //    var brandId = Guid.NewGuid();
    //    using var cancellationTokenSource = new CancellationTokenSource();

    //    var context = new BrandMonitoringContext
    //    {
    //        BrandId = brandId,
    //        BrandName = "PixelBox"
    //    };

    //    _contextProviderMock
    //        .Setup(x => x.GetAsync(brandId, It.IsAny<CancellationToken>()))
    //        .ReturnsAsync(context);

    //    cancellationTokenSource.Cancel();

    //    // Act
    //    await Assert.ThrowsAnyAsync<OperationCanceledException>(
    //        () => _sut.GenerateAndSaveAsync(
    //            brandId,
    //            cancellationTokenSource.Token));

    //    // Assert
    //    _queryGeneratorMock.Verify(
    //        x => x.Generate(It.IsAny<BrandMonitoringContext>()),
    //        Times.Never);

    //    _queryRepositoryMock.Verify(
    //        x => x.AddRangeAsync(
    //            It.IsAny<IReadOnlyCollection<MonitoringQuery>>(),
    //            It.IsAny<CancellationToken>()),
    //        Times.Never);
    //}

}
