import { apiBaseUrl } from './client';
import type {
  CreateItem,
  Item,
  ItemLocationInput,
  ItemsPage,
  Location,
  UpdateItem,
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

export async function listLocations(): Promise<Location[]> {
  const response = await request('/api/locations');
  return response.json() as Promise<Location[]>;
}

export async function listItems(parameters: URLSearchParams): Promise<ItemsPage> {
  const response = await request('/api/items?' + parameters.toString());
  return response.json() as Promise<ItemsPage>;
}

export async function getItem(id: string): Promise<Item> {
  const response = await request('/api/items/' + encodeURIComponent(id));
  return response.json() as Promise<Item>;
}

export async function createItem(body: CreateItem): Promise<Item> {
  const response = await request('/api/items', 'POST', body);
  return response.json() as Promise<Item>;
}

export async function updateItem(id: string, body: UpdateItem): Promise<Item> {
  const response = await request('/api/items/' + encodeURIComponent(id), 'PATCH', body);
  return response.json() as Promise<Item>;
}

export async function setItemLocations(id: string, locations: ItemLocationInput[]): Promise<Item> {
  const response = await request('/api/items/' + encodeURIComponent(id) + '/locations', 'PUT', { locations });
  return response.json() as Promise<Item>;
}
