using HospitalityOS.BuildingBlocks.Idempotency;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Idempotency;

/// <summary>
/// Moves the <c>Idempotency-Key</c> header into the scope's <see cref="IdempotencyKey"/> (only commands marked
/// <see cref="IIdempotentCommand"/> use it) and marks replayed responses with <c>Idempotent-Replayed: true</c>.
/// A malformed key is rejected here with 400 <c>idempotency.key_invalid</c>.
/// </summary>
internal sealed class IdempotencyKeyMiddleware(RequestDelegate next)
{
    public const string HeaderName = "Idempotency-Key";
    public const string ReplayedHeaderName = "Idempotent-Replayed";

    public async Task InvokeAsync(HttpContext context, IdempotencyKey key)
    {
        var values = context.Request.Headers[HeaderName];
        if (values.Count > 0)
        {
            if (values.Count > 1 || !IdempotencyKey.IsValid(values[0]))
            {
                await IdempotencyErrors.KeyInvalid.ToProblem().ExecuteAsync(context);
                return;
            }

            key.Set(values[0]!);
            context.Response.OnStarting(() =>
            {
                if (key.Replayed)
                {
                    context.Response.Headers[ReplayedHeaderName] = "true";
                }

                return Task.CompletedTask;
            });
        }

        await next(context);
    }
}

public static class IdempotencyApplicationBuilderExtensions
{
    /// <summary>Adds <see cref="IdempotencyKeyMiddleware"/>; place it before the endpoints, after authorization.</summary>
    public static IApplicationBuilder UseIdempotencyKey(this IApplicationBuilder app) => app.UseMiddleware<IdempotencyKeyMiddleware>();
}
