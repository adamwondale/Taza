import type { BaseRecord, DataProvider } from '@refinedev/core';
import { apiBaseUrl } from '../api/client';
import type { CreateUser, UpdateUser } from '../api/contracts';
import { ApiError } from '../api/errors';
import { createUser, listUsers, updateUser } from '../api/users';

async function unavailable(): Promise<never> {
  throw new ApiError(501, 'UNKNOWN');
}

export const dataProvider: DataProvider = {
  getApiUrl: () => apiBaseUrl + '/api',
  getList: async <TData extends BaseRecord>({ resource, pagination, filters }: Parameters<DataProvider['getList']>[0]) => {
    if (resource !== 'users') {
      return unavailable();
    }

    const params = new URLSearchParams({
      page: String(pagination?.currentPage ?? 1),
      pageSize: String(pagination?.pageSize ?? 20),
    });
    for (const filter of filters ?? []) {
      if ('field' in filter && ['q', 'role', 'isActive'].includes(filter.field)
          && (typeof filter.value === 'string' || typeof filter.value === 'boolean')) {
        params.set(filter.field, String(filter.value));
      }
    }
    const { items, total } = await listUsers(params);
    return { data: items as unknown as TData[], total };
  },
  getOne: unavailable,
  create: async <TData extends BaseRecord, TVariables>({ resource, variables }: { resource: string; variables: TVariables }) => {
    if (resource !== 'users') {
      return unavailable();
    }
    return { data: await createUser(variables as CreateUser) as unknown as TData };
  },
  update: async <TData extends BaseRecord, TVariables>({ resource, id, variables }: { resource: string; id: string | number; variables: TVariables }) => {
    if (resource !== 'users') {
      return unavailable();
    }
    return { data: await updateUser(String(id), variables as UpdateUser) as unknown as TData };
  },
  deleteOne: unavailable,
};
