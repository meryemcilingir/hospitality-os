/**
 * RFC 9457 ProblemDetails as the API answers every error: a stable `code` (`<area>.<snake_case>`), optional field
 * `errors` for validation failures and the `traceId` that links to the backend logs and traces.
 */
export interface ApiProblem {
  readonly status?: number | null;
  readonly title?: string | null;
  readonly detail?: string | null;
  readonly code?: string;
  readonly traceId?: string;
  readonly errors?: Readonly<Record<string, readonly string[]>>;
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}

/**
 * The ProblemDetails inside an HTTP error (Angular's `HttpErrorResponse.error`) or the value itself, if it looks like
 * one; otherwise `undefined`. Duck-typed so this helper stays free of Angular.
 */
export function readProblem(error: unknown): ApiProblem | undefined {
  const candidate = isRecord(error) && 'error' in error ? error['error'] : error;
  if (!isRecord(candidate)) {
    return undefined;
  }

  const code = candidate['code'];
  const status = candidate['status'];
  if (typeof code !== 'string' && typeof status !== 'number') {
    return undefined;
  }

  return candidate as ApiProblem;
}

/** The stable error code of a ProblemDetails response, e.g. `auth.invalid_credentials`. */
export function problemCode(error: unknown): string | undefined {
  return readProblem(error)?.code;
}
