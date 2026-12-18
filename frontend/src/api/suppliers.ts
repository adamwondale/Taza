import { apiBaseUrl } from './client';
import type { CreateSupplier, Supplier, SuppliersPage } from './contracts';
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

export async function listSuppliers(parameters: URLSearchParams): Promise<SuppliersPage> {
  const response = await request('/api/suppliers?' + parameters.toString());
  return response.json() as Promise<SuppliersPage>;
}

export async function createSupplier(body: CreateSupplier): Promise<Supplier> {
  const response = await request('/api/suppliers', 'POST', body);
  return response.json() as Promise<Supplier>;
}
