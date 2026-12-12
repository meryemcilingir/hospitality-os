// Composition root. Module registration and middleware are added in later Phase 0 tasks.
using HospitalityOS.Api.Health;
using HospitalityOS.Api.Observability;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservability();
builder.Services.AddHealthProbes(builder.Configuration);

var app = builder.Build();

app.MapHealthProbes();

await app.RunAsync();
