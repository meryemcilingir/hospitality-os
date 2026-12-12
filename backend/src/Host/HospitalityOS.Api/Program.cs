// Composition root. Remaining middleware (JWT authentication in 0.7, rate limiting) is added in later tasks; the order
// below follows docs/01-architecture/architecture-overview.md §4. Modules are registered in dependency order
// (docs/01-architecture/modules.md §3).
using HospitalityOS.Api.Health;
using HospitalityOS.Api.Observability;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Infrastructure.Tenancy;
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
    builder.Services.AddHospitalityProblemDetails();
    builder.Services.AddSingleton<IClock, SystemClock>();
    builder.Services.AddDispatcher();
    // Application role (hos_app), unit of work, tenant context, transaction behaviours (ADR-0012). After AddDispatcher.
    builder.Services.AddPersistence(builder.Configuration);
    builder.Services.AddHealthProbes();
    // Schemes arrive with task 0.7 (JWT); until then no request is authenticated, so no tenant context is set.
    builder.Services.AddAuthentication();
    // Fallback policy: authenticated (else 401) with a tenant context (else 403 tenant.context_missing).
    builder.Services.AddTenantAuthorization();

    builder.Services
        .AddPlatformModule()
        .AddIdentityModule()
        .AddPropertySetupModule();

    var app = builder.Build();

    // Development and tests only (Database:MigrateOnStartup), with the migration role hos_migrator.
    await app.MigrateDatabaseIfConfiguredAsync();

    // Correlation is outermost so the request summary and every log below carry CorrelationId.
    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseRequestLogging();
    // Unhandled exceptions → logged once, answered with a 500 ProblemDetails (code server.unexpected_error, traceId).
    app.UseExceptionHandler();
    app.UseStatusCodePages();
    app.UseAuthentication();
    // Tenant from the tid/pid claims; missing → empty context → refused by the fallback policy below.
    app.UseTenantContext();
    app.UseAuthorization();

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
