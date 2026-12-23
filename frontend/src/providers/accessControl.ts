import type { AccessControlProvider } from '@refinedev/core';
import type { AuthUser } from '../api/contracts';
import { getCurrentUser } from '../api/session';

const resources: Record<string, string | readonly string[] | null> = {
  dashboard: null,
  clients: 'clients.view',
  orders: 'orders.view',
  'design-queue': 'orders.upload-proof',
  items: 'items.view',
  stock: 'stock.view',
  suppliers: 'suppliers.manage',
  floor: 'tickets.view-own',
  receivables: 'prices.view',
  reports: ['reports.operational', 'reports.finance', 'reports.stock-own'],
  audit: 'audit.view',
  users: 'users.manage',
  profile: null,
};

export type Resource =
  | 'dashboard'
  | 'clients'
  | 'orders'
  | 'design-queue'
  | 'items'
  | 'stock'
  | 'suppliers'
  | 'floor'
  | 'receivables'
  | 'reports'
  | 'audit'
  | 'users'
  | 'profile';

export function canAccess(user: AuthUser | null, resource?: string): boolean {
  if (!user || !resource || !Object.hasOwn(resources, resource)) {
    return false;
  }

  const permission = resources[resource];
  if (permission === null) {
    return true;
  }
  return Array.isArray(permission)
    ? permission.some((p) => user.permissions.includes(p))
    : user.permissions.includes(permission as string);
}

export const accessControlProvider: AccessControlProvider = {
  can: async ({ resource }) => ({ can: canAccess(getCurrentUser(), resource) }),
};
