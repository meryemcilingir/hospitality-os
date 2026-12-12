using System.Diagnostics;

namespace HospitalityOS.BuildingBlocks.Dispatching;

/// <summary>Tracing for the dispatcher: one span per request. The host subscribes to <see cref="ActivitySourceName"/>.</summary>
public static class DispatcherDiagnostics
{
    public const string ActivitySourceName = "HospitalityOS.Dispatcher";

    internal static readonly ActivitySource ActivitySource = new(ActivitySourceName);
}
