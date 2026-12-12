# 0008. Own minimal dispatcher instead of MediatR/AutoMapper/MassTransit

- Status: Accepted
- Date: 2026-12-12

## Context
MediatR, AutoMapper and MassTransit moved to commercial licensing models in 2025 (with free tiers under conditions). The project is zero-budget, intended for commercial use later, and must be explainable end to end.

## Decision
- A small in-house dispatcher (`ICommandHandler<TCommand, TResult>`, `IQueryHandler<…>`, `IIntegrationEventHandler<T>`) with pipeline behaviours: logging, validation, idempotency, transaction.
- Mapping by hand or with Mapperly (source generator, no runtime reflection).
- Messaging per ADR-0003.

## Consequences
- + No licensing risk; less magic; faster startup; every line is understood.
- − We maintain ~150–300 lines of infrastructure; scope stays minimal (no notifications fan-out tricks, no streaming).

## Alternatives considered
- **MediatR under its community licence**: acceptable legally for small companies but adds a dependency whose terms may change; little value over a small own dispatcher.
- **Direct handler injection without a dispatcher**: no single place for cross-cutting behaviours.
