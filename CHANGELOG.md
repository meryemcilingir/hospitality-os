# Changelog

All notable changes to this project are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/); versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- Repository skeleton (task 0.1): .NET 10 solution `backend/HospitalityOS.slnx` with Host and BuildingBlocks projects, common build settings (nullable, built-in analyzers, code style enforced in build, warnings as errors), central package management and pinned SDK.
- Nx workspace `frontend/` with Angular apps `staff`, `guest`, `landing` (standalone, zoneless, strict) and Playwright e2e projects `staff-e2e`, `guest-e2e`; tag-based module boundary rules.
- Root `.editorconfig`.
- Frontend unit testing with Vitest (Q15) via Angular's unit-test builder; one sample test per app.
