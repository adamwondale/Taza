import type { HttpError } from '@refinedev/core';
import i18n from '../providers/i18n';

export class ApiError extends Error implements HttpError {
  constructor(
    public readonly statusCode: number,
    public readonly code: string,
    public readonly errors?: Record<string, string[]>,
  ) {
    const path = 'errors.' + code;
    super(i18n.exists(path) ? i18n.t(path) : i18n.t('errors.UNKNOWN'));
    this.name = code;
  }
}

export async function readProblem(response: Response): Promise<ApiError> {
  const body: unknown = await response.json().catch(() => null);
  const code = body !== null && typeof body === 'object' && 'code' in body && typeof body.code === 'string'
    ? body.code
    : 'UNKNOWN';
  const errors = body !== null && typeof body === 'object' && 'errors' in body && typeof body.errors === 'object' && body.errors !== null
    ? body.errors as Record<string, string[]>
    : undefined;
  return new ApiError(response.status, code, errors);
}

export function getErrorCode(error: unknown): string {
  return error instanceof ApiError ? error.code : 'UNKNOWN';
}
