import type { AuthProvider } from '@refinedev/core';
import type { LoginRequest } from '../api/contracts';
import { ApiError } from '../api/errors';
import { checkSession, getCurrentUser, signIn, signOut } from '../api/session';

export const authProvider: AuthProvider = {
  login: async (request: LoginRequest) => {
    try {
      return await signIn(request)
        ? { success: true, redirectTo: '/dashboard' }
        : { success: false, error: new ApiError(401, 'AUTH_UNAUTHENTICATED') };
    } catch (error) {
      return { success: false, error: error instanceof ApiError ? error : new ApiError(0, 'UNKNOWN') };
    }
  },
  logout: async () => {
    try {
      await signOut();
      return { success: true, redirectTo: '/login' };
    } catch (error) {
      return { success: false, error: error instanceof ApiError ? error : new ApiError(0, 'UNKNOWN') };
    }
  },
  check: async () => (await checkSession())
    ? { authenticated: true }
    : { authenticated: false, redirectTo: '/login' },
  getIdentity: async () => getCurrentUser(),
  getPermissions: async () => getCurrentUser()?.permissions ?? [],
  onError: async (error) => error instanceof ApiError && error.statusCode === 401
    ? { error, redirectTo: '/login' }
    : { error },
};
