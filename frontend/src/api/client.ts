import createClient from 'openapi-fetch';
import type { paths } from './schema';

export const apiBaseUrl = '';
export const apiClient = createClient<paths>({ baseUrl: apiBaseUrl });
