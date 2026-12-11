// The app may be served under a path prefix, so templates must not use root-absolute src or href values.
import { readdirSync, readFileSync } from 'node:fs';
import path from 'node:path';
import { describe, expect, it } from 'vitest';

const srcDir = path.resolve(import.meta.dirname, '../src');

const sourceFiles = (dir: string): string[] =>
  readdirSync(dir, { withFileTypes: true }).flatMap((e) => {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) {
      return sourceFiles(full);
    }
    return /\.(ts|html)$/.test(e.name) && !e.name.endsWith('.spec.ts') ? [full] : [];
  });

// <base href="/"> is replaced by the build's --base-href, so it is the one allowed root path.
const rootAbsoluteLiteral =
  /(?<!<base )\b(?:src|href)\s*=\s*"\/(?!\/)|'\/[\w-]+\.(?:png|svg|jpe?g|ico|webp|json)'/;

describe('base-relative paths', () => {
  const files = sourceFiles(srcDir).map((file) => ({
    file: path.relative(srcDir, file),
    text: readFileSync(file, 'utf8'),
  }));

  it('finds the source files', () => {
    expect(files.length).toBeGreaterThan(0);
  });

  it.each(files.map((f) => [f.file, f.text]))('%s has no root-absolute src or href', (_f, text) => {
    expect(text).not.toMatch(rootAbsoluteLiteral);
  });

  it('the pattern catches root-absolute paths', () => {
    expect('<a href="/">').toMatch(rootAbsoluteLiteral);
    expect(`[src]="x ? '/a.png' : 'b.png'"`).toMatch(rootAbsoluteLiteral);
    expect('<link href="https://x.org/a.css">').not.toMatch(rootAbsoluteLiteral);
    expect('<a href="./">').not.toMatch(rootAbsoluteLiteral);
    expect('<base href="/" />').not.toMatch(rootAbsoluteLiteral);
  });
});
