# Changelog

All notable changes to this project are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/); versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed
- `FakeClock` moved to the shared test helper project `HospitalityOS.Testing`.
- Transaction and idempotency pipeline behaviours moved from task 0.4b to 0.6 and 0.9 (they need the database).
- Test methods are exempt from the Async suffix naming rule.
- Naming rules now fail the build (IDE1006 enforced); constants are PascalCase.
- Aspire Dashboard image pinned to 13.6.5 instead of `latest`.

### Added
- Module skeletons (task 0.5): Platform, Identity and PropertySetup, each as a module project and a `.Contracts` project, registered in the host (`Add<Module>Module()`, `Map<Module>Endpoints()`); module docs in `docs/03-modules/`.
- Architecture tests (`HospitalityOS.ArchitectureTests`, NetArchTest): modules depend on each other only through Contracts, only `<Module>Module` is public, Contracts free of EF Core/ASP.NET Core/infrastructure, nothing depends on the host, building blocks know no module, domain free of persistence/web, acyclic sync module graph; deliberate violating samples prove the rules fail.
- Dispatcher with pipeline behaviours (task 0.4b, ADR-0008): `ICommand`/`IQuery` with exactly one handler each, `IDispatcher`, assembly scanning for handlers and FluentValidation validators; logging behaviour (scope `Module`/`RequestName`, no request content) and validation behaviour (`request.validation_failed` with camelCase field errors); one OpenTelemetry span per request.
- `Result` → RFC 9457 ProblemDetails mapping with `code`, `errors` and `traceId`; `ErrorType` → 400/403/404/409/422; unhandled exceptions → 500 `server.unexpected_error`.
- Serilog structured JSON logging (OTLP export kept), request summary logging and `X-Correlation-Id` middleware.
- BuildingBlocks primitives (task 0.4a): `Result`/`Result<T>` and typed `Error` (`Validation`, `Forbidden`, `NotFound`, `Conflict`, `BusinessRule`; codes `<area>.<snake_case>`), `Money` value object (B4 scale and range, currency mismatch throws, half-away-from-zero `Multiply`), `IClock` with `SystemClock`.
- First backend test project `HospitalityOS.BuildingBlocks.Tests` (xUnit v3 on Microsoft.Testing.Platform); runs in CI.
- GitHub Actions CI (task 0.3): backend build + test and frontend lint + test + build on every push and pull request, with NuGet/npm caching and cancellation of superseded runs; CI badge in README. Formatting is checked in CI (`dotnet format --verify-no-changes`, `nx format:check`).
- Repository skeleton (task 0.1): .NET 10 solution `backend/HospitalityOS.slnx` with Host and BuildingBlocks projects, common build settings (nullable, built-in analyzers, code style enforced in build, warnings as errors), central package management and pinned SDK.
- Nx workspace `frontend/` with Angular apps `staff`, `guest`, `landing` (standalone, zoneless, strict) and Playwright e2e projects `staff-e2e`, `guest-e2e`; tag-based module boundary rules.
- Root `.editorconfig`.
- Docker Compose stack (task 0.2): PostgreSQL 18, API image (multi-stage, non-root, Alpine + ICU/tzdata), Aspire Dashboard; secrets from `.env`, ports bound to localhost.
- API health probes `/health/live` and `/health/ready` (PostgreSQL) and OpenTelemetry export (traces, metrics, logs) via OTLP.
- Frontend unit testing with Vitest (Q15) via Angular's unit-test builder; one sample test per app.
