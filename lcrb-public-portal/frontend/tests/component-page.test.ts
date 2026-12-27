// The component page is for the browser tests only, so the app must not use it and the production build must not contain it.
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import path from 'node:path';
import { describe, expect, it } from 'vitest';

const root = path.resolve(import.meta.dirname, '..');
const dist = path.join(root, 'dist/lcrb-public-portal-frontend/browser');

const filesWith = (dir: string, text: string) =>
  readdirSync(dir, { recursive: true, encoding: 'utf8' })
    .filter((file) => /\.(ts|js|html)$/.test(file))
    .filter((file) => readFileSync(path.join(dir, file), 'utf8').includes(text));

describe('component page', () => {
  it('is not used by the app', () => {
    expect(filesWith(path.join(root, 'src'), 'component-page')).toEqual([]);
  });

  it.skipIf(!existsSync(dist))('is not in the production build', () => {
    expect(filesWith(dist, 'Shared components')).toEqual([]);
    expect(filesWith(dist, 'Sample form')).toEqual([]);
  });
});
