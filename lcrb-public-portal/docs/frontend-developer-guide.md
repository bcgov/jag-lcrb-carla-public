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
- [Update the API client](#update-the-api-client)
- [Connect a backend module](#connect-a-backend-module)
- [Feature flags](#feature-flags)
- [API errors](#api-errors)
- [Shared components and accessibility](#shared-components-and-accessibility)
- [Form engine](#form-engine)
- [Scan the packages for vulnerabilities](#scan-the-packages-for-vulnerabilities)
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
| API client | Generated from the contract. It has one call, `v1FeaturesGet` |
| Feature flags | Read from the backend at start-up. The flag `aiAssistant` shows or hides the assistant button, the AI prompt box and "Rewrite with AI" |
| Form engine | Built. No page uses it yet. The file field does not upload; the page must do it |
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
| `pnpm test:tools` | Import-boundary check (`tools/check-boundaries.ts`, allowlist `tools/boundaries-allowlist.json`), base-relative paths, and the check that the API client matches the contract |
| `pnpm boundaries` | The import-boundary check on its own; exits non-zero on a new violation |
| `pnpm api:generate` | Generate the API client from `contracts/portal-api-v1.json` |
| `pnpm format` | Prettier on `src`, `tools`, `tests`, `e2e` and the root config files |

## Make targets

Run from `lcrb-public-portal/`, where the `Makefile` is.

| Target | What it does |
|---|---|
| `make public-fe-install` | Install dependencies |
| `make public-fe-client` | Generate the API client. Run it after each contract change |
| `make public-fe-dev` | ng serve on 4220; `/api/` goes to the backend on 5200 (`make public-be-dev`) |
| `make public-fe-dev-up` | ng serve in a container with live reload on `PUBLIC_FE_DEV_PORT` (default 4220). Source is bind-mounted; `node_modules` and the Angular cache are named volumes. Also starts the backend `api` container behind `/api/` |
| `make public-fe-lint` | ESLint only |
| `make public-fe-test` | Lint, unit tests, production build, boundary check, API client check |
| `make public-fe-up` | Build and start the nginx container on `PUBLIC_FE_PORT` (default 8100), with the backend `api` container behind `/api/` (no host port). `curl localhost:8100/api/healthz` returns the backend health JSON. Its status is `Degraded` here, because the local backend has no Dataverse settings |
| `make public-fe-e2e` | Playwright smoke tests (`e2e/`) in a container against the nginx container and the backend |
| `make public-fe-e2e-sandbox` | Rebuild the nginx image with base href `/lcrb-sandbox/` and run the same smoke tests at `http://web:8080/lcrb-sandbox/`, as behind the gov proxy. Run `make public-fe-up` after it to get the `/` build back |
| `make public-fe-down` | Stop the containers, including the dev container |
| `make public-scan` | Show the known vulnerabilities in the frontend and backend packages. See [Scan the packages for vulnerabilities](#scan-the-packages-for-vulnerabilities) |

## Layout

- `src/app/core`: shell services and layout (session, header, footer, navigation, errors, overlay, progress, feature flags) and the HTTP interceptor (`http/`).
- `src/app/domain`: pure types and rules, no Angular and no browser globals.
- `src/app/data-access`: repositories and mappers; mocks live under `repositories/<module>/mock/`. `api/` is generated: do not edit it.
- `src/app/shared`: UI primitives, BC Gov components and utilities.
- `src/app/features/<feature>`: `pages`, `components`, `state`, `facades` and `<feature>.routes.ts`.
- `src/app/route-registry.ts`: stable route keys; links use `path('key')`.
- `nginx/templates/default.conf.template`: the `/lcrb…/` prefix rewrite (see [Base path](#base-path)), SPA fallback, `/healthz` for the container and `/nginx_status`, the legacy probe path still used by the deployment manifests, and the `/api/` proxy to `BACKEND_URL`. The image entrypoint renders it into `conf.d` at start and substitutes only `BACKEND_URL`. Hashed JS, CSS and fonts are cached for a year; images in `public/` keep stable names, so they are served with `no-cache` and revalidate.
- `nginx/security-headers.conf`: the security headers of the pages and assets. Each location that sets its own header must include it, because nginx drops inherited headers there.
- `proxy.conf.mjs`: the same `/api/` proxy for `ng serve`.
- `e2e/`, `tests/`, `tools/`: Playwright smoke and accessibility tests, the repo checks (import boundaries, base-relative paths, theme), and the boundary checker.
- `e2e/component-page/`: a page that shows each shared component, for the browser tests only. See [Shared components and accessibility](#shared-components-and-accessibility).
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

**Reserved addresses:** the gov proxy sends each address that starts with `/login` or `/bcservice` to SiteMinder, because the legacy portal signs in there. A page with such an address does not open from a link or after a reload. The login page is thus at `/sign-in`. `tests/reserved-paths.test.ts` fails when a page uses a reserved address.

## Security headers and the CSP

nginx adds the headers in `nginx/security-headers.conf` to each page and asset. `/api/` responses keep the headers of the backend.

The Content Security Policy (CSP) tells the browser what a page can load and run. The browser blocks all other content. It is a second barrier against injected scripts.

**`pnpm dev` and `make public-fe-dev-up` have no CSP.** Code can work there and fail in the nginx container and in OpenShift. Always run `make public-fe-e2e` before you open a pull request.

### What the CSP permits

| Rule | Permits | Example of blocked content |
|---|---|---|
| `default-src 'self'` | Scripts, API calls and all other types, from the portal only | A script from a CDN, an inline `<script>`, an `onclick="..."` attribute, a call to an external API, an embedded frame |
| `style-src 'self' 'unsafe-inline'` | Styles from the portal, and inline styles, because Angular adds component styles inline | A stylesheet from a different site |
| `font-src 'self'` | Fonts from the portal. BC Sans comes from the package `@bcgov/bc-sans` | Google Fonts |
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

The CI workflow also runs `make public-fe-e2e`. If a test fails, CI builds no image and does not deploy. Run the tests locally first, because a local run is faster to correct. CI does not run `make public-fe-e2e-sandbox`.

Import `test` and `expect` from `e2e/test.ts` in each test file, not from `@playwright/test`. It has a guard that fails the test when the CSP blocks something. The guard sees only the pages and actions in the tests, so a new page needs a test.

### How to identify a CSP problem

- **Signs:** the feature works with `pnpm dev`, but in the container an image, a font, a map or a call is missing, or the page has no styles.
- **Message:** the test output or the browser console has a line such as `violates the following Content Security Policy directive "img-src 'self' data:"`. It names the blocked item and the rule.
- **When the message names `default-src`:** there is no special rule for that type. Add one, and keep `'self'` in it.

### The `inlineCritical` setting

`inlineCritical` is `false` in `angular.json`. Keep it off. When it is on, the Angular build adds an inline script that loads the stylesheet. The CSP blocks that script, and the page loses its styles. The setting gives no speed here. On 2026-12-23, the median first display of the login page was 128 ms with it on and off, and 3484 ms (on) and 3444 ms (off) on a slow simulated network.

## Update the API client

The client in `src/app/data-access/api/` has a typed function for each backend endpoint and a type for each data class. The tool `ng-openapi-gen` makes it from `contracts/portal-api-v1.json`. Do not edit it by hand.

### When to run it

| Change | Run `make public-fe-client`? |
|---|---|
| The contract file changed: a new, changed or removed endpoint or field | Yes, in the same pull request |
| You merged a branch, and both branches changed the contract | Yes, after the merge |
| Only the UI changed | No |

The build does not run it. The client is in git, so the pull request shows what changed.

### Steps

Run from `lcrb-public-portal/`.

1. Change the backend endpoint.
2. Run `make public-be-contract`.
3. Run `make public-fe-client`.
4. Correct the frontend code that does not compile. The compiler shows each place that uses a removed or changed field.
5. Run `make public-be-test` and `make public-fe-test`.
6. Put the code, the contract and the client in one pull request.

If you forget to generate the client, the test `is equal to the client that the contract gives` fails, here and in CI. It also fails when someone edits the client by hand. Run `make public-fe-client` to correct both.

### Use the client

Only a repository calls the client. Stores call the repository, and pages use the store. Lint blocks `@angular/common/http` in all other layers.

```ts
import { Api } from '@data-access/api/api';
import { getLicence } from '@data-access/api/functions';

@Injectable({ providedIn: 'root' })
export class LicencesRepository {
  private readonly api = inject(Api);

  async find(id: string): Promise<Licence> {
    return toLicence(await this.api.invoke(getLicence, { id }));
  }
}
```

`getLicence` is an example. A mapper such as `toLicence` changes the API type into the domain type.

`core/http/api-interceptor.ts` runs for each call to `api/`. Do not repeat its work in a repository:

- It adds a new `X-Correlation-Id`.
- It shows the top progress bar until the last open request ends.
- It shows the error message. See [API errors](#api-errors).

The browser sends the session cookie, because `/api/` is on the same address as the page. Nothing sends a failed request again. Do not add a retry to a save, because it can create a duplicate record.

## Connect a backend module

Each backend module has one repository. Make it in the ticket that adds the first endpoint of the module. A later ticket adds methods to the same class.

1. Generate the client. See [Update the API client](#update-the-api-client).
2. Add the type to `domain/`. Use our own names, and not the names of the contract.
3. Add a mapper to `data-access/mappers/`. It changes the contract type into the domain type.
4. Add the class to `data-access/repositories/<module>/<module>.repository.ts`, or add a method if the class exists. Use a plain class with `providedIn: 'root'`.
5. Add a store that calls the repository and keeps the data in signals. Put it in `features/<feature>/state/`. If all features use the data, put it in `core/`.
6. Use the store in the page. Lint stops a page or a component that calls a repository.
7. Test the mapper and the repository with `provideHttpClientTesting()`. Test the store and the page with a fake repository: `{ provide: LicencesRepository, useValue: fake }`.
8. If the module has a mock, remove it. Also remove its files from the exceptions of the lint rule in `eslint.config.js`. When no mock is left, delete `mock-storage/`.

The feature flags are the example. Read these files in this order:

| Layer | File in `src/app/` |
|---|---|
| Domain type | `domain/models/feature-flags.ts` |
| Mapper | `data-access/mappers/feature-flags.mapper.ts` |
| Repository | `data-access/repositories/reference-data/reference-data.repository.ts` |
| Store | `core/feature-flags/feature-flags.store.ts` |

## Feature flags

The backend sets the flags. The app reads them one time, when it starts. To add a flag, see "Feature flags" in the [backend developer guide](./backend-developer-guide.md#feature-flags). Then add the field to `FeatureFlags` and to `toFeatureFlags`.

On a route, use `canMatch`. When the flag is off, the user sees Not Found and the page does not load:

```ts
{
  path: routePath('some.page'),
  canMatch: [requireFeature('aiAssistant')],
  loadComponent: () => import('./pages/some.page').then((m) => m.SomePage),
}
```

In a page, use the store. Give the value to a presentational component as an input:

```ts
protected readonly flags = inject(FeatureFlagsStore);
```

```html
@if (flags.isOn('aiAssistant')) {
  <bc-ai-assistant />
}
```

- The app does not wait for the flags. A flag is off until the answer arrives. Only a route with `requireFeature` waits.
- If the call fails, all flags stay off and the error message shows. A reload tries again.
- An open tab does not see a change of a flag until a reload.
- A flag only hides a feature. The backend must also refuse the calls, with `RequireFeature`.
- The flags are on or off for all users. For one role, use a permission.

## API errors

The user always sees a message for a failed call. It has the correlation ID, and it stays until the user closes it. Calls that fail with the same title share one message, with the last ID. All text is in `core/errors/error-messages.ts`.

| Status | What happens |
|---|---|
| 400 | Message. The caller gets the field errors |
| 401 | The session is cleared and the login page opens. After login, the user returns to the same page. Data that was not saved is lost |
| 403, 404, 409 | Message with the reason from the backend, or our text if there is no reason |
| 502, 503, 504 | Message: the service is not available. The backend has no log entry for the ID |
| No network | Message: check the connection |
| Other | General message. The backend reason does not show |

The caller gets an `ApiError` (`domain/models/api-error.ts`). Catch it to stop the work that depends on the call. Do not show a second message.

**Form with field errors:**

```ts
try {
  await this.licences.save(form);
} catch (error) {
  if (error instanceof ApiError) {
    this.fieldErrors.set(error.fields); // { name: ['Enter the name.'] }
  }
}
```

**Page that cannot load its data:** open the full error page. It replaces the message and shows the same ID.

```ts
private readonly routeError = inject(RouteErrorState);

try {
  this.licence.set(await this.licences.find(id));
} catch (error) {
  if (error instanceof ApiError) {
    this.routeError.showApiError(error);
  }
}
```

## Shared components and accessibility

The shared components are in `src/app/shared/ui/primitives/`. Use them in all features. Do not make a new button, field or dialog in a feature.

| Group | Components |
|---|---|
| Forms | button, input, text area, select, checkbox, radio group, switch, label |
| Layout | card, table, tabs, badge |
| Messages | alert (default, success, warning, destructive), tooltip, toast |
| Overlays | dialog, alert dialog, sheet, popover, dropdown menu |

**Code examples:** `frontend/e2e/component-page/component-page.ts` shows how to use each main component, with its label and its states. Copy the example from there.

### Theme

- The colours, the borders and the corner radius come from `@bcgov/design-tokens`. `src/styles.css` maps the official values to our theme names.
- Use the theme classes, such as `bg-primary`, `text-muted-foreground` and `border-input`. Do not use a colour code. `tests/theme.test.ts` fails when a component has one.
- Use `rem` text sizes, such as `text-sm`. Do not use `px`. The same test finds `px` text sizes.
- Buttons and fields are 40 px high. Use `size="lg"` for 48 px. Do not use `size="sm"` in a form.

### Rules for a new page or component

1. Give each field a `<label uiLabel for="...">`. This includes the select, the checkbox, the radio button and the switch.
2. For a field with an error, set `aria-invalid="true"`. Connect the message with `aria-describedby`.
3. Give an icon button an `aria-label`. If a button shows text, the accessible name must contain that text.
4. Make sure that all functions work with the keyboard only.
5. If you add or change a shared component, add it to `e2e/component-page/component-page.ts`, with its states.
6. Add your page to the list `PAGES` in `e2e/accessibility.spec.ts`.

### Tabs that load data

Angular creates the content of all tabs at once, and shows only the open tab. If a tab loads data, put its content in an `@if`. Then the content is created only when the user opens the tab:

```html
<div uiTabsContent value="history">
  @if (tab() === 'history') {
    <licence-history />
  }
</div>
```

### Tests

`make public-fe-e2e` does these checks for each page in the list:

- No WCAG 2.1 A or AA violations, in normal and high contrast. The tool is axe.
- No sideways scroll on a 320 px and a 768 px screen, and at 200% browser text size.

An automated check finds only some defects. Also do a short manual check with the keyboard and a screen reader. The tool does not check the contrast of borders, or if text is cut off.

To see the component page during development, run `pnpm ng serve --build-target lcrb-public-portal-frontend:build:development,component-page --port 4230`, and open http://localhost:4230. The production build does not contain this page. `tests/component-page.test.ts` proves it.

## Form engine

The form engine shows a step form from a configuration. Use it for each form with more than one step. The engine shows the steps, checks the answers and adds the review step. Your page adds the header and the footer, saves the draft, uploads the files and sends the form.

| Folder | Content |
|---|---|
| `domain/forms/flow-config.ts` | The types of a configuration |
| `domain/forms/flow-rules.ts` | The conditions and the checks. They have no Angular code, so a test can use them. |
| `domain/forms/business-fields.ts` | The fields that get data from the business account |
| `shared/forms/form-engine.ts` | The component `<form-engine>` |

**Example:** `frontend/e2e/component-page/sample-form.ts` has a form with each field type, and a page that uses the engine.

### Write a configuration

1. Give each step an `id` and a title.
2. Put the fields in sections. Use `columns` for two or three fields in a row.
3. Set the `type` of each field: `text`, `email`, `tel`, `number`, `date`, `time`, `textarea`, `select`, `radio`, `checkbox`, `checkbox-group` or `file`.
4. Give each field a unique `name`. The answers use this name.
5. To show a field or a section only for some answers, use `visibleWhenEquals`. The engine does not check or send a hidden field.
6. Add the checks in `validation`. The types `email` and `tel` check their format without a rule. Your own check in `validate` also gets empty answers.
7. Do not add a review step. The engine adds it, with the summary, the fee and the two declarations.

The backend must check the same rules again. The checks in the browser are only for the user.

### Fields with data from the account

If the page gives `business`, the field name decides what the field shows:

| Field name | What the user sees |
|---|---|
| `legalEntityName`, `legalName`, `businessName`, `legalBusinessName`, `bceidBusinessName` | The legal name, locked |
| `businessNumber`, `bceidBusinessNumber` | The business number, locked |
| `incorporationNumber` | The incorporation number, locked. "Not applicable" if the business has none. |
| `entityType`, `businessType`, `legalEntityType` | The type of legal entity, locked. If no option matches, the user selects one. |
| `licenceNumber`, `licenseNumber` | A list of the licences. The selected licence also fills `establishmentName`. |
| `establishmentName` with the type `select` | A list of the establishments |

Do not use these names for other data.

### Use the engine in a page

| Input | Content |
|---|---|
| `config` | The configuration |
| `prefill` | Known answers |
| `draft` | The draft that existed when the page opened. Do not pass later saves back. |
| `business` | The account data |
| `files` | The files of each file field, with the state `uploading`, `ready` or `failed` |
| `fileLimits` | The file types and the maximum size. The default is PDF or image, 25 MB. |
| `showSave` | Set it to `false` if the page has no drafts |
| `submitting` | Set it to `true` while the page sends the form |

| Output | What the page does |
|---|---|
| `answersChange`, `stepChange`, `save` | Save the draft |
| `discardDraft` | Delete the draft |
| `fileSelected`, `fileRemoved` | Upload or delete the file, then change `files` |
| `submitForm` | Send the answers. They have only the fields that the user saw. |
| `askAssistant` | Open the assistant with the question |

To see the sample form, start the component page as in [Tests](#tests), and open http://localhost:4230/#form.

## Scan the packages for vulnerabilities

`make public-scan` scans the frontend and the backend packages, with the development and the indirect packages. It uses `pnpm audit` and `dotnet list package`. It needs Node 24, pnpm, the .NET SDK and a network connection.

Run it before each release, and when a package changes. CI does not run it.

| Result | Meaning |
|---|---|
| `OK`, exit code 0 | No high or critical vulnerability. The output can show moderate and low ones |
| `FAILED`, exit code not 0 | There is a high or critical vulnerability, or a scan did not run. Read the output |

To correct a frontend finding:

1. Run `pnpm why <package>` in `frontend/`. It shows which package brings it.
2. If a new version is in the permitted range, run `pnpm update <package>`.
3. If a direct package pins the old version, upgrade the direct package with `pnpm add -D --save-exact <package>@<version>`. Without `-D`, pnpm moves a development package to `dependencies`.
4. Do not edit `pnpm-lock.yaml` by hand.
5. Run `pnpm peers check`. Make sure that there is no new warning.
6. Run `make public-fe-test`, `make public-fe-e2e` and `make public-fe-e2e-sandbox`.

After an upgrade of `@angular/build`, compare the `main-*.js` name in the build output with the name on the deployed site. If the name is the same but the size is different, change a line of code in `src/main.ts`, so that the name changes. Browsers keep this file for one year, and an old file gives a blank page.

To correct a backend finding, pin a corrected version in `backend/Directory.Packages.props`. Then run `make public-be-test`.

## Adding a feature

1. Add pages under `features/<feature>/pages` and routes in `<feature>.routes.ts`, using registry keys. Put each presentational component in its own file under `features/<feature>/components`, not inside the page file.
2. Wire the feature in `app.routes.ts` with `featureMatcher('<feature>')` and a lazy `loadChildren`.
3. If the feature loads something from a different site, follow [Security headers and the CSP](#security-headers-and-the-csp).
4. Add a browser test for the page in `e2e/`, and add the page to `e2e/accessibility.spec.ts`.
5. Run `make public-fe-test` and `make public-fe-e2e`.

## Common issues

- **It works with `pnpm dev`, but the container has no styles, or an image, font or call is missing:** the CSP blocks it. See [How to identify a CSP problem](#how-to-identify-a-csp-problem).
- **Blank page and 404 on `main-*.js` behind the proxy:** the image was built with the wrong `BASE_HREF` for that path. Check the branch mapping in [Base path](#base-path).
- **A page opens the SiteMinder login behind the proxy:** its address starts with `/login` or `/bcservice`. Change the address in `route-registry.ts`. See [Base path](#base-path).
- **Port 8100 in use:** set `PUBLIC_FE_PORT` before `make public-fe-up`.
- **Port 4220 in use:** stop `pnpm dev` on the host, or set `PUBLIC_FE_DEV_PORT` before `make public-fe-dev-up`.
- **Dev container does not pick up a new dependency:** run `make public-fe-down`, then `docker volume rm lcrb-public-portal-frontend_dev-node-modules`, then `make public-fe-dev-up`.
- **A test says that the API client is out of date:** run `make public-fe-client`. See [Update the API client](#update-the-api-client).
- **`pnpm lint` reports `no-restricted-imports` for `@angular/common/http`:** move the call to a repository.
- **`pnpm lint` reports `components do not call a repository; use a store`:** move the call to a store. See [Connect a backend module](#connect-a-backend-module). Do not add an exception.
- **`pnpm lint` reports `boundaries/dependencies`:** the import crosses a layer; move the code or import through the module's `*.repository.ts`.
- **A new boundary violation fails `pnpm test:tools`:** fix the import. Only add an entry to `tools/boundaries-allowlist.json` when the reason has been agreed in review.
