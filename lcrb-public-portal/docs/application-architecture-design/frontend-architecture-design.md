# Frontend architecture design

## Contents

- [Purpose](#purpose)
- [Layers](#layers)
- [Import rules](#import-rules)
- [Folder layout](#folder-layout)
- [domain](#domain)
- [data-access](#data-access)
  - [repositories](#repositories)
  - [api](#api)
  - [mappers](#mappers)
- [core](#core)
- [shared](#shared)
  - [shared/ui](#sharedui)
  - [shared/forms](#sharedforms)
  - [shared/util](#sharedutil)
- [features](#features)
  - [Feature routes](#feature-routes)
  - [pages](#pages)
  - [components](#components)
  - [state](#state)
  - [facades](#facades)
- [Route registry](#route-registry)
- [Tests](#tests)
- [Decision guide: where does this code go](#decision-guide-where-does-this-code-go)
- [Known gaps](#known-gaps)

## Purpose

This document describes the structure of the public portal frontend. It tells you where to put new code. It gives one example for each folder. Some folders are empty today. The examples show what goes in them when you add code.

The examples use a "licences" feature. The code in the examples is not in the application. Names and fields are examples only.

## Layers

The application has five layers. Each layer has one responsibility.

| Layer | Folder | Responsibility |
|---|---|---|
| Domain | `src/app/domain` | Types and business rules. No Angular. No browser access. |
| Data access | `src/app/data-access` | Gets and saves data. Hides the source of the data from the rest of the application. |
| Core | `src/app/core` | Application shell: session, layout, navigation, errors. One instance for the full application. |
| Shared | `src/app/shared` | UI parts, form engine and helpers. Not specific to one feature. |
| Features | `src/app/features/<feature>` | Pages and logic for one business area. |

## Import rules

ESLint (`pnpm lint`) and the boundary check (`pnpm test:tools`) enforce these rules. The build fails if you break a rule.

1. `domain` imports only `domain`. It does not import Angular.
2. `data-access` imports only `domain`, `data-access` and `shared/util`.
3. A feature can import `core`, `domain`, `data-access` and `shared`.
4. A feature does not import a different feature.
5. Only `app.routes.ts` imports a feature.
6. Outside `data-access`, import data access only through a `*.repository.ts` file.
7. Only `data-access` imports mock data.
8. Only `data-access` and `core/http` import `@angular/common/http`.
9. Links use `path('key')` from `route-registry.ts`. Do not write a literal route path.

Use the path aliases: `@domain/*`, `@data-access/*`, `@core/*`, `@shared/*`, `@features/*` and `@/*`.

## Folder layout

```
src/app/
├── core/                 Shell services and layout
├── domain/               Types and rules, one folder per business module
├── data-access/
│   ├── api/              Generated API client
│   ├── mappers/          API data to domain types
│   └── repositories/     One folder per business module
├── shared/
│   ├── ui/               Design-system components
│   ├── forms/            Form engine and validators
│   └── util/             Helpers, pipes, directives
├── features/
│   └── <feature>/
│       ├── pages/        Route components
│       ├── components/   Presentational components
│       ├── state/        Feature store
│       ├── facades/      Multi-step workflows
│       └── <feature>.routes.ts
├── app.routes.ts
└── route-registry.ts
```

## domain

**Put here:** interfaces, type unions, constants and pure functions for business rules.

**Do not put here:** Angular code, HTTP calls, `window`, `localStorage` or `document`.

**Why:** Domain code has no dependencies. You can test it with no setup. You can use it in all layers.

Example: `domain/licences/licence.ts`

```ts
export type LicenceStatus = 'active' | 'suspended' | 'expired';

export interface Licence {
  id: string;
  name: string;
  status: LicenceStatus;
  expiryDate: string;
}

export const RENEWAL_WINDOW_DAYS = 30;

export function isDueForRenewal(licence: Licence, today: Date): boolean {
  const days = (new Date(licence.expiryDate).getTime() - today.getTime()) / 86_400_000;
  return days >= 0 && days <= RENEWAL_WINDOW_DAYS;
}
```

The function receives `today` as a parameter. It does not read the clock. This makes the rule easy to test.

## data-access

Data access has three parts. Repositories are the only part that other layers use.

### repositories

**Put here:** one folder per business module. Each folder has:

- `<module>.repository.ts`: the interface and the injection token. Other layers import only this file.
- `<module>.repository.mock.ts`: the mock implementation.
- `mock/`: seed data for the mock.

**Rules:**

- Reads are signals. Writes are methods.
- The token is `providedIn: 'root'`. Its factory creates the mock.
- To use a real backend, provide a different implementation in `app.config.ts`. Do not change the consumers.
- Add a member to the interface only when a consumer needs it.

Example: `data-access/repositories/licences/licences.repository.ts`

```ts
import { InjectionToken, type Signal } from '@angular/core';
import type { Licence } from '@domain/licences/licence';
import { MockLicencesRepository } from './licences.repository.mock';

export interface LicencesRepository {
  readonly licences: Signal<Licence[]>;
  load(): Promise<void>;
}

export const LICENCES_REPOSITORY = new InjectionToken<LicencesRepository>('LicencesRepository', {
  providedIn: 'root',
  factory: () => new MockLicencesRepository(),
});
```

Example: `data-access/repositories/licences/licences.repository.mock.ts`

```ts
import { signal } from '@angular/core';
import type { Licence } from '@domain/licences/licence';
import type { LicencesRepository } from './licences.repository';
import { SEED_LICENCES } from './mock/licences';

export class MockLicencesRepository implements LicencesRepository {
  private readonly data = signal<Licence[]>(SEED_LICENCES);
  readonly licences = this.data.asReadonly();

  async load(): Promise<void> {}
}
```

The `notifications` repository is a working example in the application today.

### api

**Put here:** the API client that `make public-fe-client` generates from `contracts/portal-api-v1.json`.

**Do not:** edit generated files by hand. Generate them again when the contract changes. A test fails when the client and the contract are different.

**Status:** support files only. The backend does not publish a business API yet.

Only repository implementations use the client. A real repository looks like this:

```ts
export class HttpLicencesRepository implements LicencesRepository {
  private readonly api = inject(Api);
  private readonly data = signal<Licence[]>([]);
  readonly licences = this.data.asReadonly();

  async load(): Promise<void> {
    const response = await this.api.invoke(getLicences);
    this.data.set(response.items.map(toLicence));
  }
}
```

The interceptor in `core/http` adds the correlation ID, shows the progress bar and shows the error message. A repository does not do this work. A failed call gives an `ApiError` from `domain/models`.

Then provide it in `app.config.ts`:

```ts
{ provide: LICENCES_REPOSITORY, useClass: HttpLicencesRepository }
```

### mappers

**Put here:** pure functions that change API data into domain types, and domain types into API data.

**Why:** API names and formats can change. A mapper keeps that change in one place. The rest of the application uses domain types only.

**Status:** empty until the API client has calls.

Example: `data-access/mappers/licence.mapper.ts`

```ts
import type { Licence, LicenceStatus } from '@domain/licences/licence';
import type { LicenceDto } from '@data-access/api/models';

const STATUS: Record<number, LicenceStatus> = { 1: 'active', 2: 'suspended', 3: 'expired' };

export function toLicence(dto: LicenceDto): Licence {
  return {
    id: dto.licenceId,
    name: dto.establishmentName,
    status: STATUS[dto.statusCode] ?? 'expired',
    expiryDate: dto.expiry.slice(0, 10),
  };
}
```

Write a unit test for each mapper.

## core

**Put here:** services and components that the full application uses once. Examples in the application: `session/`, `layout/` (header, footer), `navigation/`, `errors/`, `progress/`, `http/` (the interceptor for API calls).

**Do not put here:** code for one feature. Put that code in the feature.

**Rule:** a core service is `providedIn: 'root'`. Core can read repositories through their tokens.

Example: `core/session/session-provider.ts` holds the signed-in user. Pages and guards read it. The login page writes it, and the HTTP interceptor clears it after a 401.

## shared

Shared code does not know about a business feature. If a component needs feature data, it is not shared.

### shared/ui

**Put here:** design-system components. Examples in the application: `primitives/` (button, dialog, input) and `bc-gov/` (page hero, BC logo).

**Rules:**

- Data comes in through inputs. Events go out through outputs.
- Do not inject repositories.
- Do not navigate. Give a link as an input.

Example: `shared/ui/primitives/status-badge.ts`

```ts
@Component({
  selector: 'status-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span [attr.class]="classes()">{{ label() }}</span>`,
})
export class StatusBadge {
  readonly label = input.required<string>();
  readonly tone = input<'info' | 'warning' | 'error'>('info');
  protected readonly classes = computed(() => `badge badge-${this.tone()}`);
}
```

### shared/forms

**Put here:** the form engine that builds forms from metadata, and the validator registry.

**Status:** empty. The application forms are not built yet.

**Rules:**

- A form definition is data: a list of fields with a type, a label and validator names.
- Validators are pure functions. Register each validator one time, by name.
- A feature gives the definition to the engine. The engine shows the form and returns the value.

Example: a form definition in a feature

```ts
export const CONTACT_FORM: FormDefinition = {
  fields: [
    { key: 'name', type: 'text', label: 'Full name', validators: ['required'] },
    { key: 'email', type: 'email', label: 'Email', validators: ['required', 'email'] },
  ],
};
```

Example: the validator registry in `shared/forms`

```ts
export const VALIDATORS: Record<string, ValidatorFn> = {
  required: Validators.required,
  email: Validators.email,
  postalCode: (c) => (/^[A-Z]\d[A-Z] ?\d[A-Z]\d$/i.test(c.value ?? '') ? null : { postalCode: true }),
};
```

### shared/util

**Put here:** small helpers, pipes and directives with no business meaning. Examples in the application: `class-merge.ts`, `utils.ts`.

**Rule:** `data-access` can import `shared/util`. Thus a util file must not import `ui`, `forms`, `core` or a feature.

## features

One folder for each business area. Each feature folder has the same layout. Make an empty folder when you need it.

### Feature routes

**Put here:** `<feature>.routes.ts`. It lists the routes of the feature.

**Rules:**

- Use `page()` and `routePath('key')`. Do not write a literal path.
- Load each page with a dynamic `import()`.
- `app.routes.ts` loads the feature with `featureMatcher('<feature>')` and `loadChildren`.

Example: `features/licences/licences.routes.ts`

```ts
export const routes: Routes = [
  page(routePath('licences.list'), () =>
    import('@features/licences/pages/licences.page').then((m) => m.LicencesPage),
  ),
  page(routePath('licences.detail'), () =>
    import('@features/licences/pages/licence-detail.page').then((m) => m.LicenceDetailPage),
  ),
];
```

### pages

**Put here:** one component for each route. File name: `<name>.page.ts`.

**A page:**

- gets data from a store or a repository
- reads route parameters
- sets the page layout
- gives data to components through inputs
- handles events from components
- has one `<main id="main-content" tabindex="-1">`, which is the target of the "Skip to main content" link

**A page does not:** hold large templates for parts of the page. Put each part in `components/`.

Example: `features/licences/pages/licences.page.ts`

```ts
@Component({
  selector: 'licences-page',
  imports: [LicenceCard, RenewalBanner],
  providers: [LicencesStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <renewal-banner [count]="store.dueCount()" />
    @for (licence of store.licences(); track licence.id) {
      <licence-card [licence]="licence" (renew)="store.select(licence.id)" />
    }
  `,
})
export class LicencesPage {
  protected readonly store = inject(LicencesStore);
}
```

The dashboard page is a working example in the application today.

### components

**Put here:** presentational components for this feature only.

**A component:**

- gets data through inputs
- sends events through outputs
- can compute display values from its inputs

**A component does not:**

- inject a repository, a store or a facade
- navigate, except through a link that it gets as an input
- define another component in the same file

If a second feature needs the component, move it to `shared/ui`. Then remove all feature data from it.

Example: `features/licences/components/licence-card.ts`

```ts
@Component({
  selector: 'licence-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h3>{{ licence().name }}</h3>
    <p>Expires {{ licence().expiryDate }}</p>
    <button type="button" (click)="renew.emit()">Renew</button>
  `,
})
export class LicenceCard {
  readonly licence = input.required<Licence>();
  readonly renew = output<void>();
}
```

The dashboard components `stat-card.ts`, `renewals-box.ts` and `activity-item.ts` are working examples in the application today.

### state

**Put here:** the feature store. File name: `<name>.store.ts`.

**A store:**

- is an `@Injectable` class with signals
- reads repositories
- exposes read-only signals and computed values
- has methods for state changes
- uses domain functions for business rules

**Add a store when:**

- more than one component uses the same state, or
- the state changes while the page is open, or
- the page has a lot of derived values.

A simple page that only shows repository data does not need a store. It can read the repository directly.

**Scope:** provide the store in the page `providers`. Then the state starts and stops with the page. Use `providedIn: 'root'` only when the state must stay after the user leaves the page.

**Status:** empty in all features.

Example: `features/licences/state/licences.store.ts`

```ts
@Injectable()
export class LicencesStore {
  private readonly repository = inject(LICENCES_REPOSITORY);
  private readonly selectedId = signal<string | null>(null);

  readonly licences = this.repository.licences;
  readonly dueCount = computed(
    () => this.licences().filter((l) => isDueForRenewal(l, new Date())).length,
  );
  readonly selected = computed(() => this.licences().find((l) => l.id === this.selectedId()));

  select(id: string): void {
    this.selectedId.set(id);
  }
}
```

### facades

**Put here:** code for a workflow that has more than one step, or that uses more than one repository. File name: `<name>.facade.ts`.

**Use a facade when:**

- a user action starts a sequence of calls, for example upload, pay, then refresh
- the sequence must stop and show an error if one step fails
- more than one page uses the same workflow

**Do not use a facade** for a single read or a single write. Use the store or the repository.

**Status:** empty in all features.

Example: `features/licences/facades/licence-renewal.facade.ts`

```ts
@Injectable()
export class LicenceRenewalFacade {
  private readonly licences = inject(LICENCES_REPOSITORY);
  private readonly documents = inject(DOCUMENTS_REPOSITORY);
  private readonly payments = inject(PAYMENTS_REPOSITORY);

  readonly step = signal<'idle' | 'uploading' | 'paying' | 'done' | 'failed'>('idle');

  async renew(licenceId: string, files: File[]): Promise<void> {
    try {
      this.step.set('uploading');
      await this.documents.upload(licenceId, files);
      this.step.set('paying');
      await this.payments.payRenewalFee(licenceId);
      await this.licences.load();
      this.step.set('done');
    } catch {
      this.step.set('failed');
    }
  }
}
```

The page calls `facade.renew()`. It shows `facade.step()`. The page does not know the order of the steps.

| | Store | Facade |
|---|---|---|
| Holds | State of the feature | Progress of one workflow |
| Uses | Usually one repository | Two or more repositories, or many steps |
| Needed | When state is shared or changes | Only for multi-step workflows |

## Route registry

`route-registry.ts` holds one key for each route. Routes use `routePath('key')`. Links use `path('key', params)`.

```ts
protected readonly path = path;
```

```html
<a [href]="path('licences.detail', { id: licence.id })">View</a>
```

To add a route, add a key to the registry first. Then use the key. The boundary check fails if you write a literal path.

## Tests

| What | Where | Tool |
|---|---|---|
| Domain rules, mappers, stores, facades, components | `*.spec.ts` next to the file | Vitest through `ng test` |
| Import rules | `tests/boundaries.test.ts` | Vitest |
| API client matches the contract | `tests/api-client.test.ts` | Vitest |
| User journeys | `e2e/` | Playwright, in a container |

For a store or a facade, provide a fake repository through its token:

```ts
TestBed.configureTestingModule({
  providers: [LicencesStore, { provide: LICENCES_REPOSITORY, useValue: fakeRepository }],
});
```

## Decision guide: where does this code go

| The code | Folder |
|---|---|
| Is a type or a business rule with no Angular | `domain/<module>` |
| Gets or saves data | `data-access/repositories/<module>` |
| Changes API data into domain types | `data-access/mappers` |
| Is used once by the full application shell | `core/<area>` |
| Is a UI part with no feature data | `shared/ui` |
| Is a helper with no business meaning | `shared/util` |
| Is bound to a route | `features/<feature>/pages` |
| Shows part of a page for one feature | `features/<feature>/components` |
| Holds feature state that is shared or changes | `features/<feature>/state` |
| Runs a multi-step workflow | `features/<feature>/facades` |

## Known gaps

- The dashboard uses mock licence and application data in the page. Move this data to the licences and applications repositories when they exist.
- The dashboard page computes its derived values (unread count, reminders). Move them to a store when another component needs them, or when the page gets more state.
- When you add a page, put each component in its own file in `components/`. Do not define a component in the page file.
