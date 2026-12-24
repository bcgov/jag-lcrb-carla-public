// The saved API client must equal a new one from the contract; this also finds manual edits.
import { execFileSync } from 'node:child_process';
import { mkdtempSync, readdirSync, readFileSync, rmSync, statSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { afterAll, describe, expect, it } from 'vitest';

const root = path.resolve(import.meta.dirname, '..');
const temp = mkdtempSync(path.join(tmpdir(), 'api-client-'));
afterAll(() => rmSync(temp, { recursive: true, force: true }));

function generate(contract: string, name: string): Record<string, string> {
  const output = path.join(temp, name);
  execFileSync(
    path.join(root, 'node_modules/.bin/ng-openapi-gen'),
    ['--input', contract, '--output', output],
    { cwd: root },
  );
  return filesOf(output);
}

function filesOf(dir: string): Record<string, string> {
  return Object.fromEntries(
    readdirSync(dir, { recursive: true, encoding: 'utf8' })
      .filter((file) => statSync(path.join(dir, file)).isFile())
      .sort()
      .map((file) => [file, readFileSync(path.join(dir, file), 'utf8')]),
  );
}

describe('API client', () => {
  it('is equal to the client that the contract gives', () => {
    const saved = filesOf(path.join(root, 'src/app/data-access/api'));
    const current = generate('../contracts/portal-api-v1.json', 'current');
    expect(saved, 'The API client is out of date. Run "make public-fe-client".').toEqual(current);
  });

  it('has a typed function for an endpoint', () => {
    const files = generate('tests/fixtures/sample-contract.json', 'sample');
    expect(files['fn/samples/get-sample.ts']).toContain("getSample.PATH = '/v1/samples/{id}'");
    expect(files['fn/samples/get-sample.ts']).toContain('StrictHttpResponse<SampleResponse>');
    const model = files['models/sample-response.ts'];
    expect(model).toContain('count: number;');
    expect(model).toContain('expiryDate: (string | null);');
  });
});
