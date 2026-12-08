import { HttpErrorResponse } from '@angular/common/http';
import { ProblemDetails } from './company.models';

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}

export function readProblem(error: unknown): ProblemDetails | null {
  if (!(error instanceof HttpErrorResponse)) return null;
  const body: unknown = error.error;
  if (!isObject(body) || typeof body['title'] !== 'string' || typeof body['status'] !== 'number')
    return null;
  const errors: Record<string, readonly string[]> = {};
  if (isObject(body['errors'])) {
    for (const [key, messages] of Object.entries(body['errors'])) {
      if (Array.isArray(messages))
        errors[key] = messages.filter(
          (value: unknown): value is string => typeof value === 'string',
        );
    }
  }
  return {
    type: typeof body['type'] === 'string' ? body['type'] : 'about:blank',
    title: body['title'],
    status: body['status'],
    instance: typeof body['instance'] === 'string' ? body['instance'] : '',
    detail: typeof body['detail'] === 'string' ? body['detail'] : undefined,
    errors,
  };
}

export function errorMessages(error: unknown): readonly string[] {
  const problem = readProblem(error);
  if (error instanceof HttpErrorResponse && error.status === 400 && problem) {
    const messages = Object.values(problem.errors ?? {}).flat();
    return messages.length ? messages : [problem.detail || problem.title];
  }
  return [
    error instanceof HttpErrorResponse && error.status === 0
      ? 'Unable to reach the company directory. Check your connection and try again.'
      : 'The request could not be completed. Please try again.',
  ];
}
