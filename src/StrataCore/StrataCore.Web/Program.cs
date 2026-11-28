using OrchardCore.Logging;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseNLogHost();

// StrataCore runs on the Orchard Core Framework: every StrataCore module is a tenant feature,
// enabled by the 'StrataCore' setup recipe.
builder.Services
    .AddOrchardCms()
    .AddSetupFeatures("OrchardCore.AutoSetup");

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseStaticFiles();

app.UseOrchardCore();

await app.RunAsync();

/// <summary>
/// The entry point of the StrataCore web host, public so that integration tests can host it.
/// </summary>
public partial class Program;
