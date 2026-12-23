import type { AccessControlProvider } from '@refinedev/core';
import type { AuthUser } from '../api/contracts';
import { getCurrentUser } from '../api/session';

const resources = {
  dashboard: null,
  clients: 'clients.view',
  orders: 'orders.view',
  'design-queue': 'orders.upload-proof',
  items: 'items.view',
  stock: 'stock.view',
  suppliers: 'suppliers.manage',
  floor: 'tickets.view-own',
  receivables: 'prices.view',
  users: 'users.manage',
  profile: null,
} as const;

export type Resource = keyof typeof resources;

export function canAccess(user: AuthUser | null, resource?: string): boolean {
  if (!user || !resource || !Object.hasOwn(resources, resource)) {
    return false;
  }

  const permission = resources[resource as Resource];
  return permission === null || user.permissions.includes(permission);
}

export const accessControlProvider: AccessControlProvider = {
  can: async ({ resource }) => ({ can: canAccess(getCurrentUser(), resource) }),
};
