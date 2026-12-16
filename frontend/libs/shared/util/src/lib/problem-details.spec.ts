import { httpStatusOf, isNotFound, problemCode, readProblem } from './problem-details';

describe('readProblem', () => {
  it('readProblem_http_error_with_problem_body_returns_the_problem', () => {
    const httpError = { status: 401, error: { status: 401, code: 'auth.invalid_credentials', traceId: 't-1' } };

    expect(readProblem(httpError)).toEqual({ status: 401, code: 'auth.invalid_credentials', traceId: 't-1' });
    expect(problemCode(httpError)).toBe('auth.invalid_credentials');
  });

  it('readProblem_plain_problem_returns_it', () => {
    expect(problemCode({ status: 403, code: 'auth.not_a_member' })).toBe('auth.not_a_member');
  });

  it('readProblem_non_problem_values_return_undefined', () => {
    expect(readProblem(undefined)).toBeUndefined();
    expect(readProblem('boom')).toBeUndefined();
    expect(readProblem({ error: 'network' })).toBeUndefined();
    expect(problemCode({ message: 'x' })).toBeUndefined();
  });
});

describe('isNotFound', () => {
  it('isNotFound_404_http_error_is_not_found', () => {
    expect(isNotFound({ status: 404, error: { status: 404, code: 'reservations.not_found' } })).toBe(true);
  });

  it('isNotFound_wrapped_by_resource_reads_the_cause', () => {
    expect(isNotFound(Object.assign(new Error('wrapped'), { cause: { status: 404 } }))).toBe(true);
    expect(httpStatusOf(Object.assign(new Error('wrapped'), { cause: { status: 503 } }))).toBe(503);
  });

  it('isNotFound_server_or_network_failure_is_a_load_error', () => {
    expect(isNotFound({ status: 503 })).toBe(false);
    expect(isNotFound({ status: 0 })).toBe(false);
    expect(isNotFound(new Error('offline'))).toBe(false);
    expect(isNotFound(undefined)).toBe(false);
  });
});
