// The shell skip link targets #main-content, so every page's <main> must carry that id.
import { readdirSync, readFileSync } from 'node:fs';
import path from 'node:path';
import { describe, expect, it } from 'vitest';

const appDir = path.resolve(import.meta.dirname, '../src/app');

const sourceFiles = (dir: string): string[] =>
  readdirSync(dir, { withFileTypes: true }).flatMap((e) => {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) {
      return sourceFiles(full);
    }
    return e.name.endsWith('.ts') && !e.name.endsWith('.spec.ts') ? [full] : [];
  });

describe('skip link target', () => {
  const withMain = sourceFiles(appDir)
    .map((file) => ({ file: path.relative(appDir, file), text: readFileSync(file, 'utf8') }))
    .filter(({ text }) => /<main[\s>]/.test(text));

  it('finds the page templates', () => {
    expect(withMain.length).toBeGreaterThan(0);
  });

  it.each(withMain.map((m) => [m.file, m.text]))(
    '%s has one <main id="main-content" tabindex="-1">',
    (_file, text) => {
      const mains = text.match(/<main\b[^>]*>/g) ?? [];
      expect(mains).toHaveLength(1);
      expect(mains[0]).toMatch(/\bid="main-content"/);
      expect(mains[0]).toMatch(/\btabindex="-1"/);
    },
  );
});
