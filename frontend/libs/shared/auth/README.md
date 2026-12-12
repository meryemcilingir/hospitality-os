# shared-auth

Staff authentication in the browser (ADR-0013, frontend-architecture.md §3 and §5).

- `AuthStore` (NgRx SignalStore): session, in-memory access token, permissions from `GET /api/me/permissions`;
  refresh ahead of expiry, on 401 and at startup; one refresh at a time.
- `authInterceptor`, `correlationIdInterceptor`: bearer token and `X-Correlation-Id` for `/api` and `/hubs` only.
- `authGuard`, `anonymousGuard`, `contextSelectedGuard`, `permissionGuard(permission)`.
- `*hosHasPermission` structural directive.
- `provideAuth()`: restores the session before the first navigation.
