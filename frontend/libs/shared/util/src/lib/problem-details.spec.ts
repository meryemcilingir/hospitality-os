import { problemCode, readProblem } from './problem-details';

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
