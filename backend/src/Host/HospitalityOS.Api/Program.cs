// Composition root. Module registration, middleware and health checks are added in later Phase 0 tasks.
var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

await app.RunAsync().ConfigureAwait(false);
