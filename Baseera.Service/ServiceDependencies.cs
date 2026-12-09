using Baseera.Core.KnowledgePersistence.Abstracts;
using Baseera.Core.KnowledgePipeline.Abstracts;
using Baseera.Core.KnowledgeResolution.Abstracts;
using Baseera.Core.MonitoringQueries.Abstracts;
using Baseera.Service.KnowledgePersistence;
using Baseera.Service.KnowledgePipeline;
using Baseera.Service.KnowledgeResolution;
using Baseera.Service.MonitoringQueries;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Baseera.Service;

public static class ServiceDependencies
{
    public static IServiceCollection AddServiceDependencies(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<IKnowledgeResolver, KnowledgeResolutionService>();

        services.AddScoped<IKnowledgePipeline, KnowledgePipelineService>();

        services.AddScoped<IKnowledgePersistenceService, KnowledgePersistenceService>();

        services.AddScoped<
            IMonitoringQueryService,
            MonitoringQueryService>();

        services.AddScoped<
            IMonitoringQueryGenerator,
            MonitoringQueryGenerator>();

        return services;
    }
}
