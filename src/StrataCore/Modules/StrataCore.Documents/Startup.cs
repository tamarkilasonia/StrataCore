using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.Data;
using OrchardCore.Data.Migration;
using OrchardCore.Modules;
using OrchardCore.Navigation;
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
    public override void ConfigureServices(IServiceCollection services)
    {
        services.Configure<StoreCollectionOptions>(options => options.Collections.Add(StrataCollections.Documents));
        services.AddIndexProvider<StrataDocumentIndexProvider>();
        services.AddDataMigration<DocumentMigrations>();

        services.AddScoped<IDocumentRepository, YesSqlDocumentRepository>();
        services.AddScoped<DocumentService>();

        services.AddNavigationProvider<DocumentsNavigation>();
        services.AddScoped<IWorkspaceSection, DocumentsSection>();
    }

    public override void Configure(IApplicationBuilder app, IEndpointRouteBuilder routes, IServiceProvider serviceProvider)
    {
        routes.MapDocumentEndpoints();
    }
}
