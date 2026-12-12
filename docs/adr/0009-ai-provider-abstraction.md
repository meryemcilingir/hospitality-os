# 0009. AI provider abstraction with a simulated provider and two-phase tool execution

- Status: Accepted
- Date: 2026-12-12

## Context
The AI concierge must act on behalf of guests (orders, requests). LLM output is untrusted. The free Gemini tier may use submitted data for product improvement and forbids personal data; serving users in the EEA/UK/CH requires the paid tier. A public demo cannot carry per-visitor model costs.

## Decision
- `IAiProvider` abstraction with `GeminiAiProvider` and a deterministic `SimulatedAiProvider` (default for demo tenants and tests, clearly labelled in the UI).
- Tools are an allowlist mapping to public application commands; identifiers come from the session, never from the model.
- Money/booking tools require two-phase execution: model proposes → server validates and prices → guest confirms in the UI → command executes with an idempotency key.
- Limits, PII redaction, injection test suite and full logging (rules A1–A7).

Details: `docs/01-architecture/ai-concierge.md`.

## Consequences
- + The model can never exceed the guest's own permissions; worst case is a rejected proposal.
- + Public demo is free and deterministic, while the tool/authorization pipeline is real.
- + Provider can be swapped without touching business code.
- − Simulated provider covers scripted intents only; must be honest in the UI.

## Alternatives considered
- **Model with direct DB/API access**: unacceptable risk.
- **Real model for the public demo**: cost, rate limits, terms of service.
- **Chat-only concierge (no actions)**: not differentiating.
