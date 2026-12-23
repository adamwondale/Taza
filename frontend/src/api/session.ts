import { useSyncExternalStore } from 'react';
import i18n, { toLanguage } from '../providers/i18n';
import type { AuthResponse, AuthUser, LoginRequest } from './contracts';
import { ApiError, readProblem } from './errors';
import { apiBaseUrl } from './client';

type Session = { user: AuthUser | null; status: 'unchecked' | 'authenticated' | 'anonymous' };

let session: Session = { user: null, status: 'unchecked' };
let accessToken: string | null = null;
let generation = 0;
let cookieOperations: Promise<void> = Promise.resolve();
let pendingRefresh: { generation: number; promise: Promise<boolean> } | undefined;
const listeners = new Set<() => void>();

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

function publish(next: Session) {
  session = next;
  listeners.forEach((listener) => listener());
}

function readSession() {
  return session;
}

export function useSession() {
  return useSyncExternalStore(subscribe, readSession);
}

export function getCurrentUser() {
  return session.user;
}

export function getAccessToken() {
  return accessToken;
}

export function updateCurrentUser(user: AuthUser) {
  if (session.user?.id === user.id) {
    publish({ user, status: 'authenticated' });
    void i18n.changeLanguage(toLanguage(user.language));
  }
}

function clearSession() {
  generation++;
  accessToken = null;
  publish({ user: null, status: 'anonymous' });
}

function acceptSession(payload: AuthResponse) {
  accessToken = payload.accessToken;
  publish({ user: payload.user, status: 'authenticated' });
  void i18n.changeLanguage(toLanguage(payload.user.language));
}

function changeCookie<T>(operation: () => Promise<T>): Promise<T> {
  const next = cookieOperations.then(operation);
  cookieOperations = next.then(() => undefined, () => undefined);
  return next;
}

async function sendAuth(path: '/api/auth/login' | '/api/auth/refresh' | '/api/auth/logout', body?: LoginRequest) {
  const response = await fetch(apiBaseUrl + path, {
    method: 'POST',
    credentials: 'include',
    ...(body ? { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) } : {}),
  });
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response;
}

export function signIn(body: LoginRequest) {
  clearSession();
  const started = generation;
  return changeCookie(async () => {
    if (started !== generation) {
      return false;
    }
    const response = await sendAuth('/api/auth/login', body);
    const payload = await response.json() as AuthResponse;
    if (started !== generation) {
      return false;
    }
    acceptSession(payload);
    return true;
  });
}

export async function signOut() {
  const started = ++generation;
  accessToken = null;
  try {
    await changeCookie(async () => {
      if (generation !== started) {
        return;
      }
      await sendAuth('/api/auth/logout');
    });
  } finally {
    if (generation === started) {
      publish({ user: null, status: 'anonymous' });
    }
  }
}

function refreshSession(): Promise<boolean> {
  const started = generation;
  if (pendingRefresh?.generation === started) {
    return pendingRefresh.promise;
  }

  const promise = changeCookie(async () => {
    if (generation !== started) {
      return false;
    }
    try {
      const response = await sendAuth('/api/auth/refresh');
      const payload = await response.json() as AuthResponse;
      if (generation !== started) {
        return false;
      }
      acceptSession(payload);
      return true;
    } catch {
      if (generation === started) {
        clearSession();
      }
      return false;
    }
  }).finally(() => {
    if (pendingRefresh?.generation === started) {
      pendingRefresh = undefined;
    }
  });

  pendingRefresh = { generation: started, promise };
  return promise;
}

export async function checkSession() {
  if (session.status === 'unchecked') {
    await refreshSession();
  }
  return session.status === 'authenticated';
}

function requireSameSession(started: number) {
  if (generation !== started) {
    throw new ApiError(401, 'AUTH_UNAUTHENTICATED');
  }
}

export async function authenticatedFetch(request: Request): Promise<Response> {
  const url = new URL(request.url);
  if (url.origin !== window.location.origin || !url.pathname.startsWith('/api/') || url.pathname.startsWith('/api/auth/')) {
    throw new ApiError(403, 'AUTH_FORBIDDEN');
  }
  if (!(await checkSession()) || !accessToken) {
    throw new ApiError(401, 'AUTH_UNAUTHENTICATED');
  }
  const started = generation;
  const sentToken = accessToken;
  const send = (token: string) => {
    const headers = new Headers(request.headers);
    headers.set('Authorization', 'Bearer ' + token);
    return fetch(new Request(request.clone(), { credentials: 'include', headers }));
  };

  let response = await send(sentToken);
  requireSameSession(started);
  if (response.status === 401 && !request.signal.aborted) {
    if (accessToken === sentToken) {
      await refreshSession();
    }
    requireSameSession(started);
    if (accessToken) {
      response = await send(accessToken);
      requireSameSession(started);
      if (response.status === 401) {
        clearSession();
      }
    }
  }
  return response;
}
