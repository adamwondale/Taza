import type { BaseRecord, CrudFilter, DataProvider } from '@refinedev/core';
import { createClient, getClient, listClients, updateClient } from '../api/clients';
import { apiBaseUrl } from '../api/client';
import type {
  CreateClient,
  CreateItem,
  CreateOrder,
  CreateSupplier,
  CreateUser,
  UpdateClient,
  UpdateItem,
  UpdateOrder,
  UpdateUser,
} from '../api/contracts';
import { ApiError } from '../api/errors';
import { createItem, getItem, listItems, updateItem } from '../api/items';
import { createOrder, getOrder, listOrders, updateOrder } from '../api/orders';
import { createSupplier, listSuppliers } from '../api/suppliers';
import { createUser, listUsers, updateUser } from '../api/users';

async function unavailable(): Promise<never> {
  throw new ApiError(501, 'UNKNOWN');
}

function buildListParams(
  pagination: { currentPage?: number; pageSize?: number } | undefined,
  filters: CrudFilter[] | undefined,
  allowedFields: readonly string[],
) {
  const params = new URLSearchParams({
    page: String(pagination?.currentPage ?? 1),
    pageSize: String(pagination?.pageSize ?? 20),
  });
  for (const filter of filters ?? []) {
    if ('field' in filter && allowedFields.includes(filter.field)
        && (typeof filter.value === 'string' || typeof filter.value === 'boolean')) {
      params.set(filter.field, String(filter.value));
    }
  }
  return params;
}

export const dataProvider: DataProvider = {
  getApiUrl: () => apiBaseUrl + '/api',
  getList: async <TData extends BaseRecord>({ resource, pagination, filters }: Parameters<DataProvider['getList']>[0]) => {
    if (resource === 'users') {
      const { items, total } = await listUsers(buildListParams(pagination, filters, ['q', 'role', 'isActive']));
      return { data: items as unknown as TData[], total };
    }
    if (resource === 'clients') {
      const { items, total } = await listClients(buildListParams(pagination, filters, ['q', 'type']));
      return { data: items as unknown as TData[], total };
    }
    if (resource === 'orders') {
      const params = buildListParams(pagination, filters, ['status', 'category', 'clientId', 'overdue', 'q']);
      for (const enumParam of ['status', 'category'] as const) {
        const val = params.get(enumParam);
        if (val) {
          params.set(enumParam, val.charAt(0).toUpperCase() + val.slice(1));
        }
      }
      const { items, total } = await listOrders(params);
      return { data: items as unknown as TData[], total };
    }
    if (resource === 'items') {
      const { items, total } = await listItems(buildListParams(pagination, filters, ['q', 'category', 'active']));
      return { data: items as unknown as TData[], total };
    }
    if (resource === 'suppliers') {
      const { items, total } = await listSuppliers(buildListParams(pagination, filters, ['q']));
      return { data: items as unknown as TData[], total };
    }
    return unavailable();
  },
  getOne: async <TData extends BaseRecord>({ resource, id }: Parameters<DataProvider['getOne']>[0]) => {
    if (resource === 'clients') {
      return { data: await getClient(String(id)) as unknown as TData };
    }
    if (resource === 'orders') {
      return { data: await getOrder(String(id)) as unknown as TData };
    }
    if (resource === 'items') {
      return { data: await getItem(String(id)) as unknown as TData };
    }
    return unavailable();
  },
  create: async <TData extends BaseRecord, TVariables>({ resource, variables }: { resource: string; variables: TVariables }) => {
    if (resource === 'users') {
      return { data: await createUser(variables as CreateUser) as unknown as TData };
    }
    if (resource === 'clients') {
      return { data: await createClient(variables as CreateClient) as unknown as TData };
    }
    if (resource === 'orders') {
      return { data: await createOrder(variables as CreateOrder) as unknown as TData };
    }
    if (resource === 'items') {
      return { data: await createItem(variables as CreateItem) as unknown as TData };
    }
    if (resource === 'suppliers') {
      return { data: await createSupplier(variables as CreateSupplier) as unknown as TData };
    }
    return unavailable();
  },
  update: async <TData extends BaseRecord, TVariables>({ resource, id, variables }: { resource: string; id: string | number; variables: TVariables }) => {
    if (resource === 'users') {
      return { data: await updateUser(String(id), variables as UpdateUser) as unknown as TData };
    }
    if (resource === 'clients') {
      return { data: await updateClient(String(id), variables as UpdateClient) as unknown as TData };
    }
    if (resource === 'orders') {
      return { data: await updateOrder(String(id), variables as UpdateOrder) as unknown as TData };
    }
    if (resource === 'items') {
      return { data: await updateItem(String(id), variables as UpdateItem) as unknown as TData };
    }
    return unavailable();
  },
  deleteOne: unavailable,
};
