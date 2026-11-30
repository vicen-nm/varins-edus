import { describe, expect, it } from 'vitest';
import { MAX_NAV_ITEMS, navItemsFor } from './navRules';

const user = (permissions: string[], flags: { isPlatform?: boolean; isDevice?: boolean } = {}) => ({
  isPlatform: false,
  isDevice: false,
  permissions,
  ...flags,
});

describe('navItemsFor', () => {
  it('gives no bar to a paired screen', () => {
    expect(navItemsFor(user([], { isDevice: true }))).toEqual([]);
  });

  it('gives no bar to a platform account', () => {
    expect(navItemsFor(user(['users.manage'], { isPlatform: true }))).toEqual([]);
  });

  it('gives students their five tabs', () => {
    const items = navItemsFor(user([]));

    expect(items).toHaveLength(5);
    expect(items.map((i) => i.to)).toEqual(['/', '/card', '/access/scan', '/vehicles', '/settings/display']);
  });

  it('builds the staff bar from permissions, in order', () => {
    const items = navItemsFor(user(['students.view', 'exits.manage']));

    expect(items.map((i) => i.to)).toEqual(['/', '/summary', '/students', '/exits']);
  });

  it('never shows more than the maximum', () => {
    const everything = [
      'access.view',
      'access.scan',
      'cards.scan',
      'parking.scan',
      'parking.view',
      'exits.scan',
      'exits.manage',
      'visits.view',
      'vehicles.view',
      'students.view',
    ];

    expect(navItemsFor(user(everything))).toHaveLength(MAX_NAV_ITEMS);
  });

  it('gives no bar when no permission maps to a tab', () => {
    expect(navItemsFor(user(['branding.manage']))).toEqual([]);
  });
});