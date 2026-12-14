import { apiBaseUrl } from './client';
import type { CreateUser, UpdateUser, User, UsersPage } from './contracts';
import { readProblem } from './errors';
import { authenticatedFetch } from './session';

async function request(path: string, method = 'GET', body?: unknown) {
  const response = await authenticatedFetch(new Request(new URL(apiBaseUrl + path, window.location.origin), {
    method,
    ...(body ? { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) } : {}),
  }));
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response;
}

export async function listUsers(parameters: URLSearchParams): Promise<UsersPage> {
  const response = await request('/api/users?' + parameters.toString());
  return response.json() as Promise<UsersPage>;
}

export async function createUser(body: CreateUser): Promise<User> {
  const response = await request('/api/users', 'POST', body);
  return response.json() as Promise<User>;
}

export async function updateUser(id: string, body: UpdateUser): Promise<User> {
  const response = await request('/api/users/' + encodeURIComponent(id), 'PATCH', body);
  return response.json() as Promise<User>;
}

export async function deactivateUser(id: string) {
  await request('/api/users/' + encodeURIComponent(id) + '/deactivate', 'POST');
}

export async function resetUserPassword(id: string, newPassword: string) {
  await request('/api/users/' + encodeURIComponent(id) + '/reset-password', 'POST', { newPassword });
}
