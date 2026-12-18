import { apiBaseUrl } from './client';
import type {
  CheckDuplicateClientResult,
  Client,
  ClientDetail,
  ClientsPage,
  CreateClient,
  UpdateClient,
} from './contracts';
import { readProblem } from './errors';
import { authenticatedFetch } from './session';

async function request(path: string, method = 'GET', body?: unknown) {
  const response = await authenticatedFetch(new Request(new URL(apiBaseUrl + path, window.location.origin), {
    method,
    ...(body !== undefined ? { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) } : {}),
  }));
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response;
}

export async function listClients(parameters: URLSearchParams): Promise<ClientsPage> {
  const response = await request('/api/clients?' + parameters.toString());
  return response.json() as Promise<ClientsPage>;
}

export async function getClient(id: string): Promise<ClientDetail> {
  const response = await request('/api/clients/' + encodeURIComponent(id));
  return response.json() as Promise<ClientDetail>;
}

export async function createClient(body: CreateClient): Promise<Client> {
  const response = await request('/api/clients', 'POST', body);
  return response.json() as Promise<Client>;
}

export async function updateClient(id: string, body: UpdateClient): Promise<Client> {
  const response = await request('/api/clients/' + encodeURIComponent(id), 'PATCH', body);
  return response.json() as Promise<Client>;
}

export async function checkDuplicateClient(body: {
  phones?: string[];
  tin?: string | null;
  excludeClientId?: string;
}): Promise<CheckDuplicateClientResult> {
  const response = await request('/api/clients/check-duplicate', 'POST', body);
  return response.json() as Promise<CheckDuplicateClientResult>;
}
