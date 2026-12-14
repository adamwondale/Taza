import { apiBaseUrl } from './client';
import type { Me, Preferences } from './contracts';
import { readProblem } from './errors';
import { authenticatedFetch, updateCurrentUser } from './session';

export async function getProfile(signal?: AbortSignal): Promise<Me> {
  const request = new Request(new URL(apiBaseUrl + '/api/me', window.location.origin), { signal });
  const response = await authenticatedFetch(request);
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response.json() as Promise<Me>;
}

export async function setPreferences(preferences: Preferences) {
  const request = new Request(new URL(apiBaseUrl + '/api/me', window.location.origin), {
    method: 'PATCH',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(preferences),
  });
  const response = await authenticatedFetch(request);
  if (!response.ok) {
    throw await readProblem(response);
  }
  const profile = await response.json() as Me;
  updateCurrentUser(profile);
  return profile;
}
