using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.PropertySetup.Contracts.IntegrationEvents;

/// <summary><c>property.settings-changed</c> v1: the property's settings were configured or changed (domain-events.md).</summary>
/// <remarks><c>ChangedKeys</c>: camelCase names of the settings that changed (all of them on first configuration).</remarks>
public sealed record PropertySettingsChanged(IReadOnlyList<string> ChangedKeys) : IIntegrationEvent
{
    public static string EventType => "property.settings-changed";

    public static int SchemaVersion => 1;
}
