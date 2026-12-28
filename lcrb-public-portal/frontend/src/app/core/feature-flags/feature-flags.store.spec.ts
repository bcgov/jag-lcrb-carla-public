import { Component, inject } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, type Routes } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ReferenceDataRepository } from '@data-access/repositories/reference-data/reference-data.repository';
import type { FeatureFlags } from '@domain/models/feature-flags';
import { FeatureFlagsStore, requireFeature } from './feature-flags.store';

@Component({ template: '' })
class Blank {}

@Component({ template: `{{ flags.isOn('aiAssistant') }}` })
class Reader {
  protected readonly flags = inject(FeatureFlagsStore);
}

let answer: { resolve: (flags: FeatureFlags) => void; reject: (error: Error) => void };
let promise: Promise<FeatureFlags>;
const featureFlags = vi.fn(() => promise);
const loadPage = vi.fn(() => Promise.resolve(Blank));

const guarded: Routes = [
  { path: 'assistant', canMatch: [requireFeature('aiAssistant')], loadComponent: loadPage },
];

beforeEach(() => {
  promise = new Promise((resolve, reject) => (answer = { resolve, reject }));
  featureFlags.mockClear();
  loadPage.mockClear();
  TestBed.configureTestingModule({
    providers: [
      { provide: ReferenceDataRepository, useValue: { featureFlags } },
      provideRouter([
        { path: 'open', component: Blank },
        ...guarded,
        // The same shape as a lazy feature in app.routes.ts, which consumes no segment.
        {
          matcher: ([first]) => (first?.path === 'lazy' ? { consumed: [] } : null),
          loadChildren: () => Promise.resolve([{ ...guarded[0], path: 'lazy' }]),
        },
        { path: '**', component: Blank, data: { notFound: true } },
      ]),
    ],
  });
});

const isNotFound = () =>
  TestBed.inject(Router).routerState.snapshot.root.firstChild?.data['notFound'] === true;

describe('FeatureFlagsStore', () => {
  it('is off until the answer arrives, then updates the component', async () => {
    const fixture = TestBed.createComponent(Reader);
    const el = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
    expect(el.textContent).toBe('false');
    answer.resolve({ aiAssistant: true });
    await TestBed.inject(FeatureFlagsStore).loaded;
    await fixture.whenStable();
    expect(el.textContent).toBe('true');
  });

  it('makes one call for many readers', () => {
    TestBed.createComponent(Reader);
    TestBed.createComponent(Reader);
    expect(featureFlags).toHaveBeenCalledTimes(1);
  });

  it('stays off when the call fails', async () => {
    const flags = TestBed.inject(FeatureFlagsStore);
    answer.reject(new Error('no backend'));
    await flags.loaded;
    expect(flags.isOn('aiAssistant')).toBe(false);
  });
});

describe('requireFeature', () => {
  it.each(['/assistant', '/lazy'])('opens %s when the flag is on', async (url) => {
    answer.resolve({ aiAssistant: true });
    await TestBed.inject(Router).navigateByUrl(url);
    expect(isNotFound()).toBe(false);
    expect(loadPage).toHaveBeenCalledTimes(1);
  });

  it.each(['/assistant', '/lazy'])(
    'shows not found for %s when the flag is off, and does not load the page',
    async (url) => {
      answer.resolve({ aiAssistant: false });
      await TestBed.inject(Router).navigateByUrl(url);
      expect(isNotFound()).toBe(true);
      expect(loadPage).not.toHaveBeenCalled();
    },
  );

  it('shows not found when the flags do not load', async () => {
    answer.reject(new Error('no backend'));
    await TestBed.inject(Router).navigateByUrl('/assistant');
    expect(isNotFound()).toBe(true);
  });

  it('waits for a late answer, but a route with no flag does not wait', async () => {
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/open');
    expect(router.url).toBe('/open');
    const opened = router.navigateByUrl('/assistant');
    await new Promise((done) => setTimeout(done, 20));
    expect(router.url).toBe('/open');
    answer.resolve({ aiAssistant: true });
    await opened;
    expect(router.url).toBe('/assistant');
    expect(isNotFound()).toBe(false);
  });
});
