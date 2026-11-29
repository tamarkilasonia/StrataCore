using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.Data;
using Microsoft.Extensions.Configuration;
using OrchardCore.Data.Migration;
using OrchardCore.Environment.Shell.Configuration;
using OrchardCore.Modules;
using OrchardCore.Navigation;
using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Documents.Api;
using StrataCore.Documents.Indexes;
using StrataCore.Documents.Migrations;
using StrataCore.Documents.Navigation;
using StrataCore.Documents.Services;
using StrataCore.Workspace;

namespace StrataCore.Documents;

public sealed class Startup : StartupBase
{
    private readonly IShellConfiguration _shellConfiguration;

    public Startup(IShellConfiguration shellConfiguration)
    {
        _shellConfiguration = shellConfiguration;
    }

    public override void ConfigureServices(IServiceCollection services)
    {
        services.Configure<StoreCollectionOptions>(options => options.Collections.Add(StrataCollections.Documents));
        services.AddIndexProvider<StrataDocumentIndexProvider>();
        services.AddDataMigration<DocumentMigrations>();

        services.AddScoped<IUnitOfWork, YesSqlUnitOfWork>();
        services.AddScoped<YesSqlDocumentRepository>();
        services.AddScoped<IDocumentRepository>(sp => sp.GetRequiredService<YesSqlDocumentRepository>());
        services.AddScoped<DocumentService>();
        services.AddScoped<DocumentVersioningService>();
        services.AddSingleton<IDocumentContentStore, FileSystemDocumentContentStore>();
        services.AddScoped<IDocumentPanelProvider, VersionsPanelProvider>();
        services.AddSingleton(_ => _shellConfiguration.GetSection("StrataCore:Documents").Get<DocumentStorageOptions>() ?? new DocumentStorageOptions());

        services.AddNavigationProvider<DocumentsNavigation>();
        services.AddScoped<IWorkspaceSection, DocumentsSection>();
    }

    public override void Configure(IApplicationBuilder app, IEndpointRouteBuilder routes, IServiceProvider serviceProvider)
    {
        routes.MapDocumentEndpoints();
        routes.MapVersionEndpoints();
    }
}
