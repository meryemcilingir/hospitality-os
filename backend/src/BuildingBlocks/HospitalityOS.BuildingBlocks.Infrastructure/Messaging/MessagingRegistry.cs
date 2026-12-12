using System.Collections.Frozen;
using System.Reflection;
using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Messaging;

/// <summary>What one module contributes: its schema (outbox and/or inbox) and the assembly with its consumers.</summary>
internal sealed record ModuleMessagingRegistration(string Schema, bool HasOutbox, Assembly? ConsumerAssembly);

/// <summary>One consumer: a handler type for one event type, deduplicated by the inbox of its module's schema.</summary>
internal sealed record ConsumerRegistration(string Name, Type HandlerType, Type EventType, string InboxSchema);

/// <summary>Event types, outbox schemas and consumers of every registered module, built once at startup.</summary>
internal sealed class MessagingRegistry
{
    public MessagingRegistry(IEnumerable<ModuleMessagingRegistration> modules)
    {
        var registrations = modules.ToList();
        OutboxSchemas = [.. registrations.Where(module => module.HasOutbox).Select(module => module.Schema).Distinct(StringComparer.Ordinal)];

        var consumers = registrations
            .Where(module => module.ConsumerAssembly is not null)
            .SelectMany(module => FindConsumers(module.ConsumerAssembly!, module.Schema))
            .ToList();
        Consumers = consumers
            .GroupBy(consumer => EventTypeName(consumer.EventType), StringComparer.Ordinal)
            .ToFrozenDictionary(group => group.Key, group => (IReadOnlyList<ConsumerRegistration>)[.. group], StringComparer.Ordinal);
    }

    public IReadOnlyList<string> OutboxSchemas { get; }

    /// <summary>Consumers per event type string.</summary>
    public FrozenDictionary<string, IReadOnlyList<ConsumerRegistration>> Consumers { get; }

    public IReadOnlyList<ConsumerRegistration> ConsumersOf(string eventType) =>
        Consumers.TryGetValue(eventType, out var consumers) ? consumers : [];

    /// <summary>The outbox schema of an event type: its module prefix, which must have a registered outbox.</summary>
    public string OutboxSchemaFor(string eventType)
    {
        var dot = eventType.IndexOf('.', StringComparison.Ordinal);
        var schema = dot > 0 ? eventType[..dot] : eventType;
        return OutboxSchemas.Contains(schema, StringComparer.Ordinal)
            ? schema
            : throw new InvalidOperationException(
                $"Event '{eventType}' belongs to schema '{schema}', which has no registered outbox (AddModuleMessaging(\"{schema}\", hasOutbox: true)).");
    }

    public static string EventTypeName(Type eventType) =>
        (string)eventType.GetProperty(nameof(IIntegrationEvent.EventType), BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

    public static int SchemaVersionOf(Type eventType) =>
        (int)eventType.GetProperty(nameof(IIntegrationEvent.SchemaVersion), BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

    internal static IEnumerable<ConsumerRegistration> FindConsumers(Assembly assembly, string inboxSchema) =>
        assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false })
            .SelectMany(type => type.GetInterfaces()
                .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>))
                .Select(contract => new ConsumerRegistration(type.FullName!, type, contract.GenericTypeArguments[0], inboxSchema)));
}
