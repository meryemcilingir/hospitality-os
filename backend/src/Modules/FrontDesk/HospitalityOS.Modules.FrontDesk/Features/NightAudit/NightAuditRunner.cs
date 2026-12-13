using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Observability;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HospitalityOS.Modules.FrontDesk.Features.NightAudit;

/// <summary>
/// The night audit orchestrator (messaging-and-consistency.md §1): every step is a command in its <b>own</b> DI scope and
/// transaction, with the caller's tenant, property and correlation. A failing step is rolled back, recorded as failed and
/// stops the run; resuming runs the steps that are not completed (each is idempotent).
/// </summary>
internal sealed partial class NightAuditRunner(IServiceScopeFactory scopes, ITenantContext tenant, ICorrelationContext correlation, ILogger<NightAuditRunner> logger)
{
    /// <summary>Starts the audit of the current business date (step 1) and runs it.</summary>
    public async Task<Result<Guid>> StartAsync(CancellationToken cancellationToken)
    {
        var started = await InScopeAsync(dispatcher => dispatcher.SendAsync(new StartNightAudit(), cancellationToken));
        if (started.IsSuccess)
        {
            await RunAsync(started.Value, cancellationToken);
        }

        return started;
    }

    /// <summary>Runs every step of the run that is not completed yet, in order, until one fails.</summary>
    public async Task RunAsync(Guid runId, CancellationToken cancellationToken)
    {
        for (var number = 2; number <= Domain.NightAudit.NightAuditRun.StepNames.Count; number++)
        {
            string? error;
            try
            {
                var result = await InScopeAsync(dispatcher => dispatcher.SendAsync(new RunNightAuditStep(runId, number), cancellationToken));
                error = result.IsFailure ? result.Error.Code : null;
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                LogStepFailed(logger, exception, number);
                error = exception.Message;
            }

            if (error is not null)
            {
                await InScopeAsync(dispatcher => dispatcher.SendAsync(new FailNightAuditStep(runId, number, error), cancellationToken));
                return;
            }
        }
    }

    private async Task<TResult> InScopeAsync<TResult>(Func<IDispatcher, Task<TResult>> action)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().Set(tenant.RequireTenantId(), tenant.PropertyId);
        if (correlation.CorrelationId is { } correlationId)
        {
            services.GetRequiredService<CorrelationContext>().Set(correlationId);
        }

        return await action(services.GetRequiredService<IDispatcher>());
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Night audit step {Step} failed; the run can be resumed")]
    private static partial void LogStepFailed(ILogger logger, Exception exception, int step);
}
