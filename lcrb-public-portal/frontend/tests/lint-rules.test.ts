// The lint rules that keep repositories and HTTP out of components.
import path from 'node:path';
import { ESLint } from 'eslint';
import { describe, expect, it } from 'vitest';

const root = path.resolve(import.meta.dirname, '..');
const eslint = new ESLint({ cwd: root });

const REPOSITORY =
  "import { ReferenceDataRepository } from '@data-access/repositories/reference-data/reference-data.repository';\nexport const r = ReferenceDataRepository;\n";
const HTTP = "import { HttpClient } from '@angular/common/http';\nexport const h = HttpClient;\n";

async function blocked(file: string, code: string): Promise<boolean> {
  const [result] = await eslint.lintText(code, { filePath: path.join(root, 'src/app', file) });
  return result.messages.some((message) => message.ruleId === 'no-restricted-imports');
}

describe('lint rules', () => {
  it.each([
    'features/licences/pages/sample.page.ts',
    'features/licences/components/sample.ts',
    'core/layout/sample.ts',
    'core/shell/sample.page.ts',
    'core/assistant/sample.ts',
    'shared/ui/primitives/sample.ts',
  ])('block a repository and HTTP in %s', async (file) => {
    expect(await blocked(file, REPOSITORY)).toBe(true);
    expect(await blocked(file, HTTP)).toBe(true);
  });

  it.each([
    'features/licences/state/sample.store.ts',
    'features/licences/facades/sample.facade.ts',
    'core/feature-flags/sample.store.ts',
  ])('permit a repository but not HTTP in %s', async (file) => {
    expect(await blocked(file, REPOSITORY)).toBe(false);
    expect(await blocked(file, HTTP)).toBe(true);
  });

  it('keep the HTTP rule in a file that is an exception for repositories', async () => {
    expect(await blocked('core/layout/header.ts', REPOSITORY)).toBe(false);
    expect(await blocked('core/layout/header.ts', HTTP)).toBe(true);
  });
});
