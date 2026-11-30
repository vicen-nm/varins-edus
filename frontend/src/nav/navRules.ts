import type { UserInfo } from '../api/types';

export type NavItem = { to: string; label: string };

type NavUser = Pick<UserInfo, 'isPlatform' | 'isDevice' | 'permissions'>;

export const MAX_NAV_ITEMS = 5;

const HOME: NavItem = { to: '/', label: 'Inicio' };

const STUDENT_ITEMS: NavItem[] = [
  HOME,
  { to: '/card', label: 'Carné' },
  { to: '/access/scan', label: 'Comida' },
  { to: '/vehicles', label: 'Motos' },
  { to: '/settings/display', label: 'Pantalla' },
];

// Staff: the first entries the account can use, in this order. The home page lists everything else.
const STAFF_ITEMS: { item: NavItem; anyOf: string[] }[] = [
  {
    item: { to: '/summary', label: 'Resumen' },
    anyOf: [
      'access.view',
      'parking.view',
      'visits.view',
      'exits.manage',
      'vehicles.view',
      'students.view',
      'audit.view',
    ],
  },
  { item: { to: '/cards/scan', label: 'Verificar' }, anyOf: ['cards.scan'] },
  { item: { to: '/parking/scan', label: 'Parqueo' }, anyOf: ['parking.scan'] },
  { item: { to: '/exits/scan', label: 'Salidas' }, anyOf: ['exits.scan'] },
  { item: { to: '/access/manual', label: 'Comedor' }, anyOf: ['access.scan'] },
  { item: { to: '/students', label: 'Estudiantes' }, anyOf: ['students.view'] },
  { item: { to: '/vehicles/review', label: 'Vehículos' }, anyOf: ['vehicles.view'] },
  { item: { to: '/exits', label: 'Permisos' }, anyOf: ['exits.manage'] },
  { item: { to: '/visits', label: 'Visitas' }, anyOf: ['visits.view'] },
];

// Hiding buttons is only a convenience: the server enforces every permission.
export function navItemsFor(user: NavUser): NavItem[] {
  if (user.isDevice || user.isPlatform) {
    return [];
  }

  if (user.permissions.length === 0) {
    return STUDENT_ITEMS;
  }

  const staff = STAFF_ITEMS.filter((entry) => entry.anyOf.some((p) => user.permissions.includes(p))).map(
    (entry) => entry.item,
  );

  const items = [HOME, ...staff].slice(0, MAX_NAV_ITEMS);

  // A bar with only "Inicio" adds nothing.
  return items.length > 1 ? items : [];
}