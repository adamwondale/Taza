import type { DataProvider } from '@refinedev/core';
import { apiBaseUrl } from '../api/client';

async function unavailable(): Promise<never> {
  throw Object.assign(new Error('This resource has no API in P00.'), { statusCode: 501 });
}

export const dataProvider: DataProvider = {
  getApiUrl: () => `${apiBaseUrl}/api`,
  getList: unavailable,
  getOne: unavailable,
  create: unavailable,
  update: unavailable,
  deleteOne: unavailable,
};
