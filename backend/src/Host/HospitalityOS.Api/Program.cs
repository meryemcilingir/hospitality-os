// Composition root. Remaining middleware (auth, tenant context, rate limiting) is added in later Phase 0 tasks; the
// order below follows docs/01-architecture/architecture-overview.md §4. Modules are registered in dependency order
// (docs/01-architecture/modules.md §3).
using HospitalityOS.Api.Health;
using HospitalityOS.Api.Observability;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Identity;
using HospitalityOS.Modules.Platform;
using HospitalityOS.Modules.PropertySetup;
using Serilog;

SerilogSetup.CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.AddSerilogLogging();
    builder.AddObservability();
    builder.Services.AddHealthProbes(builder.Configuration);
    builder.Services.AddHospitalityProblemDetails();
    builder.Services.AddSingleton<IClock, SystemClock>();
    builder.Services.AddDispatcher();

    builder.Services
        .AddPlatformModule()
        .AddIdentityModule()
        .AddPropertySetupModule();

    var app = builder.Build();

    // Correlation is outermost so the request summary and every log below carry CorrelationId.
    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseRequestLogging();
    // Unhandled exceptions → logged once, answered with a 500 ProblemDetails (code server.unexpected_error, traceId).
    app.UseExceptionHandler();
    app.UseStatusCodePages();

    app.MapHealthProbes();
    app.MapPlatformEndpoints();
    app.MapIdentityEndpoints();
    app.MapPropertySetupEndpoints();

    await app.RunAsync();
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "API terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}
