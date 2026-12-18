# 0019. Product name vs internal code name

- Status: Accepted
- Date: 2026-12-16 (revised 2026-12-18: the name)

## Context
The product was built under the working name "HospitalityOS" (open question Q1). The owner chose the product name
**Tonoz** (toh-NOZ: Turkish for vault, the arched structure that carries the whole building), domain **tonoz.app**. The
working name is also woven into the code: .NET namespaces and projects (`HospitalityOS.*`, `HospitalityOS.slnx`), EF Core
migrations (their namespaces and snapshots), database roles (`hos_app`, `hos_migrator`, `hos_platform`), the `hos-`
prefix of components, CSS and Tailwind utilities, span tags (`hospitalityos.*`), environment variables, Docker service
and image names, the JWT issuer and the repository name.

## Decision
1. **Tonoz is the product name** — everything a user, visitor or reader sees: the wordmark (Cormorant Garamond, as
   before), page titles, demo and landing copy, the OpenAPI document's title and description, README and documentation
   prose.
2. **HospitalityOS / `hos` stays the internal code name** for every identifier listed above. It is not shown to users.
3. A rename of the internal identifiers may happen later, as its own decision, if there is ever a reason for it (for
   example a public package or a customer-facing database). The GitHub repository name is decided separately.

## Consequences
- No churn in namespaces, migrations, database roles or deployment configuration; existing databases, tokens and
  environments keep working.
- Two names exist side by side. New user-visible text uses Tonoz; new code follows the existing `HospitalityOS.*` /
  `hos` conventions. A repository-wide search for "HospitalityOS" is expected to find code identifiers only.
- The user-visible strings in the staff app are checked by tests (page title, wordmark).

## Alternatives considered
- **Rename everything now.** Touches every project, namespace and migration, the database roles (a new volume or a
  migration of roles and grants), environment variables and CI — large, risky churn for no user-visible gain.
- **Keep "HospitalityOS" as the product name.** Generic and hard to protect as a trademark; Q1 asked for a short,
  distinctive name.

## History
<!-- The staff E2E brand test reads the bold names in this section and fails if any of them appears in the UI. -->
- 2026-12-18: **Cortile** (accepted 2026-12-16) and **Avlu** were dropped because both conflict with existing software
  brands. The product name is Tonoz.
