# Public portal frontend: developer guide

## Contents

- [Overview](#overview)
- [Current state](#current-state)
- [Prerequisites](#prerequisites)
- [Environment](#environment)
- [Commands](#commands)
- [Make targets](#make-targets)
- [Layout](#layout)
- [Base path](#base-path)
- [Security headers and the CSP](#security-headers-and-the-csp)
- [Adding a feature](#adding-a-feature)
- [Common issues](#common-issues)

## Overview

Angular frontend for the new LCRB public portal, where applicants and licensees sign in, apply for and manage licences. It is organised into core, domain, data-access, shared and feature layers, with one folder per feature under `src/app/features/`.

The code is in `lcrb-public-portal/frontend/`. The production image is a static build served by unprivileged nginx on port 8080, with an SPA fallback and `/healthz`. nginx proxies `/api/` to the backend and strips the prefix, so `/api/healthz` on the frontend shows that the backend is reachable. CI (`ci-cllc-public-frontend-gha.yml`) runs lint, unit tests, build and `pnpm test:tools`, then writes `public/version.json` (version `1.0.<run_number>`, git ref, commit, build date, repo) into the image as `/version.json`. The file is git-ignored. The app can be served under a path prefix such as `/lcrb-sandbox/`; see [Base path](#base-path).

Keep this guide up to date as part of each change: setup, commands, Make targets, ports, layout and the current state below.

## Current state

Update this section as features are built or mocks are replaced.

| Area | State |
|---|---|
| Login | Mock role picker (5 roles, demo identities, session in localStorage) |
| Dashboard | Built; stats, activity and renewals are page data. Its presentational parts are in `features/dashboard/components/` |
| Notifications | Mock repository backed by localStorage (header bell and dashboard) |
| AI prompt box, assistant button, header search, drafts panel, smart reminders | Render but do nothing yet |
| Other features | Folder and empty `<feature>.routes.ts` only; their URLs land on Not Found |

## Prerequisites

- Node 24 and pnpm 12 (`corepack enable`; the version is pinned by `packageManager` in `package.json`).
- Docker with compose, for the container and the e2e tests.

## Environment

| Variable | Default | Used by |
|---|---|---|
| `PUBLIC_FE_PORT` | `8100` | Host port of the nginx container |
| `PUBLIC_FE_DEV_PORT` | `4220` | Host port of the live-reload dev container |
| `BASE_URL` | `http://web:8080` | Playwright target inside the compose network. Test paths are relative to it, so it can include a prefix such as `/lcrb-sandbox/` |
| `BASE_HREF` | `/` | Docker build arg: the `--base-href` of the production build. CI sets it per branch (see [Base path](#base-path)) |
| `BACKEND_URL` | Image: `http://cllc-public-app-gha:8080` (the OpenShift Service). Compose: `http://api:8080`. `pnpm dev`: `http://localhost:5200` (`make public-be-dev`) | Backend address behind `/api/`, read by nginx at container start and by `proxy.conf.mjs` |

See `frontend/.env.example`. No other configuration is needed. `BACKEND_URL` is set by the image and compose; export it only to point `pnpm dev` at another backend.

## Commands

Run from `lcrb-public-portal/frontend/`.

| Command | What it does |
|---|---|
| `pnpm install --frozen-lockfile` | Install dependencies |
| `pnpm dev` | ng serve on http://localhost:4220 |
| `pnpm lint` | ESLint: TypeScript, Angular, template accessibility, layer rules and braces on every `if`/`else`/loop body (`curly`) (`eslint.config.js`) |
| `pnpm test` | Unit tests (Vitest via `ng test`) |
| `pnpm build` | Production build to `dist/lcrb-public-portal-frontend/browser` |
| `pnpm test:tools` | Import-boundary check (`tools/check-boundaries.ts`, allowlist `tools/boundaries-allowlist.json`) |
| `pnpm boundaries` | The import-boundary check on its own; exits non-zero on a new violation |
| `pnpm format` | Prettier on `src`, `tools`, `tests`, `e2e` and the root config files |

## Make targets

Run from `lcrb-public-portal/`, where the `Makefile` is.

| Target | What it does |
|---|---|
| `make public-fe-install` | Install dependencies |
| `make public-fe-dev` | ng serve on 4220; `/api/` goes to the backend on 5200 (`make public-be-dev`) |
| `make public-fe-dev-up` | ng serve in a container with live reload on `PUBLIC_FE_DEV_PORT` (default 4220). Source is bind-mounted; `node_modules` and the Angular cache are named volumes. Also starts the backend `api` container behind `/api/` |
| `make public-fe-lint` | ESLint only |
| `make public-fe-test` | Lint, unit tests, production build, boundary check |
| `make public-fe-up` | Build and start the nginx container on `PUBLIC_FE_PORT` (default 8100), with the backend `api` container behind `/api/` (no host port). `curl localhost:8100/api/healthz` returns the backend health JSON. Its status is `Degraded` here, because the local backend has no Dataverse settings |
| `make public-fe-e2e` | Playwright smoke tests (`e2e/`) in a container against the nginx container and the backend |
| `make public-fe-e2e-sandbox` | Rebuild the nginx image with base href `/lcrb-sandbox/` and run the same smoke tests at `http://web:8080/lcrb-sandbox/`, as behind the gov proxy. Run `make public-fe-up` after it to get the `/` build back |
| `make public-fe-down` | Stop the containers, including the dev container |

## Layout

- `src/app/core`: shell services and layout (session, header, footer, navigation, errors, overlay, progress).
- `src/app/domain`: pure types and rules, no Angular and no browser globals.
- `src/app/data-access`: repositories; mocks live under `repositories/<module>/mock/`.
- `src/app/shared`: UI primitives, BC Gov components and utilities.
- `src/app/features/<feature>`: `pages`, `components`, `state`, `facades` and `<feature>.routes.ts`.
- `src/app/route-registry.ts`: stable route keys; links use `path('key')`.
- `nginx/templates/default.conf.template`: the `/lcrb…/` prefix rewrite (see [Base path](#base-path)), SPA fallback, `/healthz` for the container and `/nginx_status`, the legacy probe path still used by the deployment manifests, and the `/api/` proxy to `BACKEND_URL`. The image entrypoint renders it into `conf.d` at start and substitutes only `BACKEND_URL`. Hashed JS, CSS and fonts are cached for a year; images in `public/` keep stable names, so they are served with `no-cache` and revalidate.
- `nginx/security-headers.conf`: the security headers of the pages and assets. Each location that sets its own header must include it, because nginx drops inherited headers there.
- `proxy.conf.mjs`: the same `/api/` proxy for `ng serve`.
- `e2e/`, `tests/`, `tools/`: Playwright smoke tests, the import-boundary and base-relative path tests, and the boundary checker.
- `eslint.config.js`: lint config. `boundaries/dependencies` enforces the layer imports in the editor; `tools/eslint-alias-resolver.cjs` resolves the tsconfig path aliases for it. Domain-to-Angular imports, literal route paths, browser globals in domain and import cycles are checked only by `pnpm test:tools`.

## Base path

The gov proxy serves the portal under a path prefix: `https://dev.justice.gov.bc.ca/lcrb-sandbox/` forwards to the OpenShift route. Two parts make this work, the same way as the legacy portal:

1. **Build time.** The Docker build arg `BASE_HREF` sets `<base href>` (`pnpm build --base-href`). CI picks it from the branch:

   | Branch | Image tag | `BASE_HREF` |
   |---|---|---|
   | `develop`, `test` | `dev`, `test` | `/lcrb/` |
   | `master` | `prod` | `/` |
   | `p1-portal-redesign`, `dv-migration` | `sandbox-dev` | `/lcrb-sandbox/` |
   | other | none | `/` |

2. **nginx.** `rewrite ^/lcrb[^/]*/(.*) /$1 last;` strips any `/lcrb…/` prefix before the locations, so one config serves `/`, `/lcrb/` and `/lcrb-sandbox/`, including `/api/` and `/healthz`.

In templates and `index.html`, write asset and link paths without a leading `/` (`bc-logo.png`, `href="./"`), so they resolve against the base href. `tests/base-relative-paths.test.ts` fails on root-absolute `src` or `href` values. No OpenShift setting is needed.

## Security headers and the CSP

nginx adds the headers in `nginx/security-headers.conf` to each page and asset. `/api/` responses keep the headers of the backend.

The Content Security Policy (CSP) tells the browser what a page can load and run. The browser blocks all other content. It is a second barrier against injected scripts.

**`pnpm dev` and `make public-fe-dev-up` have no CSP.** Code can work there and fail in the nginx container and in OpenShift. Always run `make public-fe-e2e` before you open a pull request.

### What the CSP permits

| Rule | Permits | Example of blocked content |
|---|---|---|
| `default-src 'self'` | Scripts, API calls and all other types, from the portal only | A script from a CDN, an inline `<script>`, an `onclick="..."` attribute, a call to an external API, an embedded frame |
| `style-src 'self' 'unsafe-inline'` | Styles from the portal, and inline styles, because Angular adds component styles inline | A stylesheet from a different site |
| `font-src` | Fonts from the portal and `www2.gov.bc.ca` (BC Sans) | Google Fonts |
| `img-src 'self' data:` | Images from the portal and `data:` images | Map tiles, an image from a different site, a `blob:` preview of an upload |
| `form-action 'self'` | Forms that post to the portal | A form that posts to a payment site |
| `frame-ancestors 'none'` | Nothing | A different page that shows the portal in a frame |

### When your feature needs a new address

1. Try to use the portal itself. Put the asset in `public/`, install the library as a package, or call the external system through the backend.
2. If that is not possible, add the address to the matching rule in `nginx/security-headers.conf`. For an API call, add a `connect-src 'self' <address>` rule. For an embedded frame, add a `frame-src <address>` rule. For a worker, add a `worker-src` rule.
3. Use the full host, such as `https://tiles.example.gov.bc.ca`. Do not use `*` or `https:`.
4. Do not add `'unsafe-inline'` or `'unsafe-eval'` for scripts. They remove the protection. Ask the team first.
5. Add a browser test that opens the page and uses the feature.
6. Run the tests below. Name the new address in the pull request.

### Tests to run

| When | Command | What it shows |
|---|---|---|
| Before each pull request that changes a page, an asset, a library, nginx or `angular.json` | `make public-fe-e2e` | Fails when the CSP blocks something on a page that a test opens. Also checks the headers |
| The same changes | `make public-fe-e2e-sandbox` | The same tests under `/lcrb-sandbox/` |
| To look at a page yourself | `make public-fe-up`, then open `http://localhost:8100` with the browser console open | A message for each blocked item |

The CI workflow does not run the browser tests, so run them locally.

Import `test` and `expect` from `e2e/test.ts` in each test file, not from `@playwright/test`. It has a guard that fails the test when the CSP blocks something. The guard sees only the pages and actions in the tests, so a new page needs a test.

### How to identify a CSP problem

- **Signs:** the feature works with `pnpm dev`, but in the container an image, a font, a map or a call is missing, or the page has no styles.
- **Message:** the test output or the browser console has a line such as `violates the following Content Security Policy directive "img-src 'self' data:"`. It names the blocked item and the rule.
- **When the message names `default-src`:** there is no special rule for that type. Add one, and keep `'self'` in it.

### The `inlineCritical` setting

`inlineCritical` is `false` in `angular.json`. Keep it off. When it is on, the Angular build adds an inline script that loads the stylesheet. The CSP blocks that script, and the page loses its styles. The setting gives no speed here. On 2026-12-23, the median first display of the login page was 128 ms with it on and off, and 3484 ms (on) and 3444 ms (off) on a slow simulated network.

## Adding a feature

1. Add pages under `features/<feature>/pages` and routes in `<feature>.routes.ts`, using registry keys. Put each presentational component in its own file under `features/<feature>/components`, not inside the page file.
2. Wire the feature in `app.routes.ts` with `featureMatcher('<feature>')` and a lazy `loadChildren`.
3. If the feature loads something from a different site, follow [Security headers and the CSP](#security-headers-and-the-csp).
4. Add a browser test for the page in `e2e/`.
5. Run `make public-fe-test` and `make public-fe-e2e`.

## Common issues

- **It works with `pnpm dev`, but the container has no styles, or an image, font or call is missing:** the CSP blocks it. See [How to identify a CSP problem](#how-to-identify-a-csp-problem).
- **Blank page and 404 on `main-*.js` behind the proxy:** the image was built with the wrong `BASE_HREF` for that path. Check the branch mapping in [Base path](#base-path).
- **Port 8100 in use:** set `PUBLIC_FE_PORT` before `make public-fe-up`.
- **Port 4220 in use:** stop `pnpm dev` on the host, or set `PUBLIC_FE_DEV_PORT` before `make public-fe-dev-up`.
- **Dev container does not pick up a new dependency:** run `make public-fe-down`, then `docker volume rm lcrb-public-portal-frontend_dev-node-modules`, then `make public-fe-dev-up`.
- **`pnpm lint` reports `boundaries/dependencies`:** the import crosses a layer; move the code or import through the module's `*.repository.ts`.
- **A new boundary violation fails `pnpm test:tools`:** fix the import. Only add an entry to `tools/boundaries-allowlist.json` when the reason has been agreed in review.
