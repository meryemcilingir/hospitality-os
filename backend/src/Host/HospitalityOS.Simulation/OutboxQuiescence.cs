using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;

namespace HospitalityOS.Simulation;

/// <summary>
/// Waits until every module's outbox is delivered, so the next step sees the consumers' effects (a folio opened by
/// Billing, a departure task created by Housekeeping, the board updated by Insights). A message that failed during the
/// run stops it: the data would otherwise be silently incomplete.
/// </summary>
public sealed class OutboxQuiescence(IOutboxAdministration outbox)
{
    private static readonly TimeSpan _poll = TimeSpan.FromMilliseconds(20);
    private int? _failedAtStart;

    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        while (true)
        {
            var backlog = await outbox.GetBacklogAsync(timeout.Token).ConfigureAwait(false);
            _failedAtStart ??= backlog.Failed;
            if (backlog.Failed > _failedAtStart)
            {
                throw new SimulationStepException($"{backlog.Failed - _failedAtStart} integration event(s) failed during the run; see the outbox ('Failed').");
            }

            if (backlog.Undelivered == 0)
            {
                return;
            }

            await Task.Delay(_poll, timeout.Token).ConfigureAwait(false);
        }
    }
}
