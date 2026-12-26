// Colours come from the theme in styles.css, and text sizes are relative, so the user's settings reach every page.
import { readdirSync, readFileSync } from 'node:fs';
import path from 'node:path';
import { expect, it } from 'vitest';

const appDir = path.resolve(import.meta.dirname, '../src/app');

const filesWith = (pattern: RegExp) =>
  readdirSync(appDir, { recursive: true, encoding: 'utf8' })
    .filter((file) => file.endsWith('.ts'))
    .filter((file) => pattern.test(readFileSync(path.join(appDir, file), 'utf8')));

it('no component has a fixed colour code', () => {
  expect(filesWith(/-\[#[0-9a-fA-F]{3,8}\]/)).toEqual([]);
});

it('no component has a text size in px', () => {
  expect(filesWith(/text-\[[\d.]+px\]/)).toEqual([]);
});
