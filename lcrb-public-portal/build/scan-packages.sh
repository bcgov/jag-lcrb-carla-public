#!/usr/bin/env bash
# Shows known vulnerabilities in the frontend and backend packages. Fails on a high or critical one.
set -uo pipefail
cd "$(dirname "$0")/.."
failed=0

echo "== Frontend packages"
# Moderate and low findings pass. A scan without a report fails.
if ! report=$(cd frontend && pnpm audit); then
  grep '^Severity:' <<<"$report" | grep -qvE 'high|critical' || failed=1
fi
echo "$report"

echo "== Backend packages"
# The restore skips its own audit, because it stops with an error before the list shows.
if report=$(cd backend && dotnet restore Portal.slnx -p:NuGetAudit=false && dotnet list Portal.slnx package --vulnerable --include-transitive --no-restore); then
  # dotnet exits with 0 when it finds a vulnerability.
  grep -qE '(High|Critical) +https?://' <<<"$report" && failed=1
else
  failed=1
fi
echo "$report"

if [ "$failed" -ne 0 ]; then
  echo "FAILED: a package has a high or critical vulnerability, or a scan did not run. See the output above." >&2
  exit 1
fi
echo "OK: no high or critical vulnerability."
