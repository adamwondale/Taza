export const roles = [
  'firstManager', 'secondManager', 'designer', 'accountant', 'printLead',
  'printOperator', 'garmentLead', 'garmentOperator', 'systemAdmin',
] as const;

export type Role = typeof roles[number];
export type CalendarPreference = 'ethiopian' | 'gregorian';

export type LoginRequest = { userName: string; password: string; rememberDevice?: boolean };
export type AuthUser = {
  id: string;
  userName: string;
  name: string;
  role: Role;
  floor: number;
  language: string;
  calendarPref: string;
  permissions: readonly string[];
};
export type AuthResponse = { accessToken: string; user: AuthUser };
export type Me = AuthUser & { serverToday: string };
export type Preferences = { language?: string; calendarPref?: string };
export type User = Omit<AuthUser, 'permissions'> & { phone?: string | null; isActive: boolean };
export type CreateUser = { userName: string; name: string; role: Role; floor: number; password: string; phone?: string | null };
export type UpdateUser = Partial<Omit<CreateUser, 'userName' | 'password'>> & { isActive?: boolean };
export type UsersPage = { items: User[]; total: number };

export const clientTypes = ['individual', 'company'] as const;
export type ClientType = typeof clientTypes[number];

export type Client = {
  id: string;
  name: string;
  type: ClientType;
  contactPerson?: string | null;
  phones: string[];
  telegram?: string | null;
  whatsApp?: string | null;
  email?: string | null;
  address?: string | null;
  tin?: string | null;
  creditLimit?: number | null;
  notes?: string | null;
  createdAt: string;
};

export type ClientOrderSummary = {
  id: string;
  orderNo: string;
  title: string;
  status: string;
  deadline: string;
};

export type ClientDetail = Client & {
  orders: ClientOrderSummary[];
};

export type CreateClient = {
  name: string;
  type: ClientType;
  phones: string[];
  contactPerson?: string | null;
  telegram?: string | null;
  whatsApp?: string | null;
  email?: string | null;
  address?: string | null;
  tin?: string | null;
  creditLimit?: number | null;
  notes?: string | null;
};

export type UpdateClient = CreateClient;
export type ClientsPage = { items: Client[]; total: number };

export type DuplicateClientMatch = {
  id: string;
  name: string;
  matchedOn: string;
};

export type CheckDuplicateClientResult = {
  duplicates: DuplicateClientMatch[];
};

export const itemCategories = ['Paper', 'Ink', 'Plate', 'Fabric', 'Thread', 'Packaging', 'Other'] as const;

export type Location = {
  id: string;
  code: string;
  nameEn: string;
  nameAm: string;
  floor: number;
};

export type ItemLocation = {
  locationId: string;
  locationCode: string;
  locationNameEn: string;
  locationNameAm: string;
  floor: number;
  reorderLevel: number;
  onHand: number;
  reserved: number;
};

export type ItemLocationInput = {
  locationCode: string;
  reorderLevel: number;
};

export type Item = {
  id: string;
  code: string;
  nameEn: string;
  nameAm: string;
  category: string;
  unit: string;
  standardCost?: number;
  active: boolean;
  locations: ItemLocation[];
};

export type CreateItem = {
  code: string;
  nameEn: string;
  nameAm: string;
  category: string;
  unit: string;
  standardCost?: number;
  active?: boolean;
  locations?: ItemLocationInput[];
};

export type UpdateItem = {
  code: string;
  nameEn: string;
  nameAm: string;
  category: string;
  unit: string;
  standardCost: number;
  active: boolean;
};

export type ItemsPage = { items: Item[]; total: number };

export type Supplier = {
  id: string;
  name: string;
  phone?: string | null;
  itemsNote?: string | null;
};

export type CreateSupplier = {
  name: string;
  phone?: string | null;
  itemsNote?: string | null;
};

export type SuppliersPage = { items: Supplier[]; total: number };
