// The gov proxy sends every address that starts with one of these to SiteMinder, so a page there does not open.
import { expect, it } from 'vitest';
import { ROUTES } from '../src/app/route-registry';

const RESERVED = ['login', 'bcservice'];

it('no page address starts with an address that the gov proxy reserves', () => {
  const blocked = Object.values(ROUTES).filter((route) =>
    RESERVED.some((prefix) => route.toLowerCase().startsWith(prefix)),
  );
  expect(blocked).toEqual([]);
});
