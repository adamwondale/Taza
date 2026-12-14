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
