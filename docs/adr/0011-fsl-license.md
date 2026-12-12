# 0011. Source-available licence (FSL-1.1-ALv2)

- Status: Accepted
- Date: 2026-12-12

## Context
The code must be publicly readable for portfolio reviewers, while protecting the option to commercialise the product later.

## Decision
- Public repository under the **Functional Source License 1.1, Apache 2.0 future licence (FSL-1.1-ALv2)**.
- README describes the project as **source-available**, not open source.
- `LICENSE.md` contains the official licence text verbatim (from fsl.software), with the licensor name and year filled in.

## Consequences
- + Anyone can read, learn from and use the code for non-competing purposes; each version converts to Apache 2.0 two years after release.
- + Competing commercial use is not permitted during that period.
- − Some companies avoid non-OSI licences for contributions; irrelevant for a solo project.
- This is not legal advice; review with a lawyer before commercial launch.

## Alternatives considered
- **MIT/Apache now**: maximal openness, no commercial protection.
- **AGPL**: open source but deters some reviewers' companies from engaging with the code.
- **Private repository**: protects code but destroys portfolio value.
