# shared-api-client

Typed client for the HospitalityOS API, **generated** — never edited by hand.

| File                  | Role                                                                                                                                                           |
| --------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `openapi.json`        | The API contract, written by the backend (`HOS_UPDATE_OPENAPI=1 dotnet test` in `backend/`). The backend test `ApiContractTests` fails when it is out of date. |
| `ng-openapi-gen.json` | Generator settings (Q5: ng-openapi-gen, functions only, no services).                                                                                          |
| `src/lib/generated/`  | Output of `npm run api:generate`. CI fails when it differs from a fresh generation.                                                                            |

Usage: inject `Api` and call a generated function, e.g. `await api.invoke(login, { body })`. Each function is a
separate export, so an app bundles only the operations it calls.
