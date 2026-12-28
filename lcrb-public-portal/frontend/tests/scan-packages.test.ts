// The package scan, run with fake pnpm and dotnet commands.
import { spawnSync } from 'node:child_process';
import { chmodSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

const script = path.resolve(import.meta.dirname, '../../build/scan-packages.sh');
const CLEAN = 'exit 0';
let bin: string;

beforeEach(() => (bin = mkdtempSync(path.join(tmpdir(), 'scan-'))));
afterEach(() => rmSync(bin, { recursive: true }));

function scan(pnpm: string, dotnet: string) {
  for (const [name, body] of Object.entries({ pnpm, dotnet })) {
    writeFileSync(path.join(bin, name), `#!/usr/bin/env bash\n${body}\n`);
    chmodSync(path.join(bin, name), 0o755);
  }
  const env = { ...process.env, PATH: `${bin}:${process.env['PATH']}` };
  const { status, stdout } = spawnSync('bash', [script], { env, encoding: 'utf8' });
  return { status, stdout };
}

// Like the real command: --audit-level limits which findings cause exit code 1.
const pnpmFinding = (severity: string) =>
  `echo "${severity} sample-js"; [[ "$*" == *"--audit-level high"* && "${severity}" == moderate ]] && exit 0; exit 1`;
// Like the real command: exit code 0 with a finding.
const dotnetFinding = (severity: string) =>
  `[[ "$1" == list ]] && echo "   > Sample.Net   1.0.0   1.0.0   ${severity}   https://github.com/advisories/GHSA-x"; exit 0`;

describe('package scan', () => {
  it('passes without findings', () => {
    expect(scan(CLEAN, CLEAN).status).toBe(0);
  });

  it('shows moderate findings and passes', () => {
    const { status, stdout } = scan(pnpmFinding('moderate'), dotnetFinding('Moderate'));
    expect(stdout).toContain('moderate sample-js');
    expect(stdout).toMatch(/Sample\.Net.*Moderate/);
    expect(status).toBe(0);
  });

  it.each(['high', 'critical'])(
    'fails on a %s frontend finding and still scans the backend',
    (severity) => {
      const { status, stdout } = scan(pnpmFinding(severity), dotnetFinding('Low'));
      expect(stdout).toContain(`${severity} sample-js`);
      expect(stdout).toContain('Sample.Net');
      expect(status).toBe(1);
    },
  );

  it.each(['High', 'Critical'])('fails on a %s backend finding', (severity) => {
    const { status, stdout } = scan(CLEAN, dotnetFinding(severity));
    expect(stdout).toMatch(new RegExp(`Sample\\.Net.*${severity}`));
    expect(status).toBe(1);
  });

  it.each(['restore', 'list'])('fails when dotnet %s fails', (command) => {
    expect(scan(CLEAN, `[[ "$1" == ${command} ]] && exit 1; exit 0`).status).toBe(1);
  });

  it('fails when pnpm cannot reach the registry', () => {
    expect(scan('exit 1', CLEAN).status).toBe(1);
  });
});
