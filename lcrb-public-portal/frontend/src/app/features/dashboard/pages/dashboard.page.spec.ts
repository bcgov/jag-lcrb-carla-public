import { Component, type Type } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AIAssistant } from '../components/ai-assistant';
import { DraftsPanel } from '../components/drafts-panel';
import { SmartReminders } from '../components/smart-reminders';
import { StartHere } from '../components/start-here';
import { SessionProvider } from '@core/session/session-provider';
import { NOTICES } from '@data-access/repositories/notifications/mock/notices';
import { markAllNoticesRead } from '@data-access/repositories/notifications/notices-store';
import { ReferenceDataRepository } from '@data-access/repositories/reference-data/reference-data.repository';
import { DashboardPage } from './dashboard.page';
import { RenewalsBox } from '../components/renewals-box';

@Component({ template: '' })
class Blank {}

async function mount<T>(type: Type<T>): Promise<{ fixture: ComponentFixture<T>; el: HTMLElement }> {
  const fixture = TestBed.createComponent(type);
  fixture.detectChanges();
  await fixture.whenStable();
  fixture.detectChanges();
  await fixture.whenStable();
  return { fixture, el: fixture.nativeElement as HTMLElement };
}

let aiAssistant: boolean;

beforeEach(() => {
  aiAssistant = true;
  localStorage.clear();
  sessionStorage.clear();
  TestBed.configureTestingModule({
    providers: [
      provideRouter([{ path: '**', component: Blank }]),
      {
        provide: ReferenceDataRepository,
        useValue: { featureFlags: () => Promise.resolve({ aiAssistant }) },
      },
    ],
  });
});
afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

describe('DashboardPage', () => {
  it.each([true, false])('AI parts follow the flag (%s), and the reminders stay', async (on) => {
    aiAssistant = on;
    const { el } = await mount(DashboardPage);
    expect(el.querySelector('bc-ai-assistant') !== null).toBe(on);
    expect(el.textContent?.includes('Rewrite with AI')).toBe(on);
    expect(el.textContent).toContain('Smart reminders');
  });

  it('renders the hero, quick actions, stats and recent activity with their links', async () => {
    vi.stubGlobal('fetch', vi.fn());
    TestBed.inject(SessionProvider).login({
      role: 'licensee',
      firstName: 'Matt',
      lastName: 'Harding',
      organization: 'X',
    } as never);
    const { el } = await mount(DashboardPage);
    expect(el.querySelector('h1')?.textContent).toContain('Welcome to the LCRB Portal');
    expect(el.textContent).toContain('What would you like to do today?');
    const quick = [...el.querySelectorAll('quick-action-card a')].map((a) =>
      a.getAttribute('href'),
    );
    expect(quick).toEqual([
      '/applications/new',
      '/establishment-planner',
      '/licence-finder',
      '/applications',
    ]);

    const stats = [...el.querySelectorAll('dashboard-stat-card a')];
    expect(stats.map((a) => a.getAttribute('href'))).toEqual([
      '/licences',
      '/applications?status=pending',
      '/licences?filter=renewal',
      '/notices',
    ]);
    const unread = NOTICES.filter((n) => !n.read).length;
    expect(stats[3].textContent).toContain(String(unread));
    expect(stats[1].getAttribute('class')).toBe(
      'block p-6 rounded-lg border transition-colors hover:border-primary bg-bc-warning-bg border-bc-warning',
    );
    expect(stats[0].getAttribute('class')).toBe(
      'block p-6 rounded-lg border transition-colors hover:border-primary bg-white',
    );

    const activity = [...el.querySelectorAll('a[dashboardActivityItem]')];
    expect(activity.map((a) => a.getAttribute('href'))).toEqual([
      '/applications/submitted/LP-125998',
      '/licences/326739',
    ]);
    expect(activity[0].querySelector('span')?.getAttribute('class')).toBe(
      'text-xs font-medium px-2.5 py-1 rounded-full bg-blue-100 text-blue-800',
    );

    expect(el.querySelector('smart-reminders')).toBeTruthy();
    expect((globalThis.fetch as ReturnType<typeof vi.fn>).mock.calls).toHaveLength(0);
  });
  it('updates the unread count and reminder after all notices are marked read', async () => {
    TestBed.inject(SessionProvider).login({
      role: 'licensee',
      firstName: 'Matt',
      lastName: 'Harding',
      organization: 'X',
    } as never);
    const { fixture, el } = await mount(DashboardPage);
    const unreadCard = () => el.querySelectorAll('dashboard-stat-card a')[3];
    expect(unreadCard().textContent).toContain(String(NOTICES.filter((n) => !n.read).length));
    expect(el.querySelector('smart-reminders')?.textContent).toContain('unread notice');

    markAllNoticesRead();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(unreadCard().textContent).toContain('0');
    expect(el.querySelector('smart-reminders')?.textContent).not.toContain('unread notice');
  });
});

describe('RenewalsBox', () => {
  async function renewals(now: string, licences: { expiryDate: string }[]) {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(now));
    const fixture = TestBed.createComponent(RenewalsBox);
    fixture.componentRef.setInput('licences', licences);
    await fixture.whenStable();
    return fixture.nativeElement.querySelector('a') as HTMLAnchorElement;
  }

  it('shows expired plus due-soon on a fixed clock', async () => {
    const a = await renewals('2026-11-02T10:00:00-08:00', [
      { expiryDate: '2026-06-20' },
      { expiryDate: '2026-12-01' },
      { expiryDate: '2027-03-15' },
    ]);
    expect(a.getAttribute('href')).toBe('/licences?filter=renewal');
    expect(a.getAttribute('class')).toBe(
      'flex items-center gap-4 text-left p-5 rounded-lg border transition-shadow hover:shadow-md bg-red-50 border-red-300',
    );
    expect(a.textContent).toContain('1 licence has expired');
    expect(a.textContent).toContain('Renew immediately. 1 more is due within 30 days.');
    expect(a.textContent).toContain('2');
  });

  it('shows due soon and all-clear states', async () => {
    expect(
      (await renewals('2026-11-02', [{ expiryDate: '2026-11-20' }, { expiryDate: '2026-11-25' }]))
        .textContent,
    ).toContain('2 licences up for renewal');
    const ok = await renewals('2026-11-02', [{ expiryDate: '2027-11-20' }]);
    expect(ok.textContent).toContain('No renewals needed');
    expect(ok.querySelectorAll('div.text-3xl')).toHaveLength(0);
  });
});

describe('StartHere', () => {
  it('shows after the first render, links the three steps and dismisses once', async () => {
    const { fixture, el } = await mount(StartHere);
    expect(el.querySelector('aside')?.getAttribute('aria-label')).toBe(
      'New here? Start with the Planner',
    );
    const links = [...el.querySelectorAll('ol a')].map((a) => [
      a.textContent?.trim(),
      a.getAttribute('href'),
    ]);
    expect(links).toEqual([
      ['Plan your establishment', '/establishment-planner'],
      ['Find the right licence type', '/licence-finder'],
      ['Start the application', '/applications/new'],
    ]);
    const action = el.querySelector('a[data-slot="button"]') as HTMLAnchorElement;
    expect(action.getAttribute('href')).toBe('/establishment-planner');
    expect(action.className).toContain('bg-primary text-white hover:bg-primary-hover');
    (
      el.querySelector(
        'button[aria-label="Dismiss: New here? Start with the Planner"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(el.querySelector('aside')).toBeNull();
    expect(localStorage.length).toBe(1);
  });
});

describe('DraftsPanel', () => {
  it('renders nothing without drafts', async () => {
    const { el } = await mount(DraftsPanel);
    expect(el.querySelector('section')).toBeNull();
  });
});

describe('AIAssistant (inline)', () => {
  it('renders the prompt box and clears it on submit without showing messages', async () => {
    vi.useFakeTimers();
    const fixture = TestBed.createComponent(AIAssistant);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const input = el.querySelector('input') as HTMLInputElement;
    expect(input.placeholder).toBe('Enter a prompt here');
    expect(input.className).toContain('h-14 pl-4 pr-24 text-base rounded-lg border-2 border-input');
    expect([...el.querySelectorAll('.sr-only')].map((s) => s.textContent)).toEqual([
      'AI suggestions',
      'Voice input',
    ]);
    input.value = 'renew';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    el.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    fixture.detectChanges();
    expect(input.value).toBe('');
    vi.advanceTimersByTime(1000);
    fixture.detectChanges();
    expect(el.textContent).not.toContain('I can help you with');
  });
});

describe('SmartReminders', () => {
  it('lists reminders from the items and makes no request on Rewrite with AI', async () => {
    vi.stubGlobal('fetch', vi.fn());
    const fixture = TestBed.createComponent(SmartReminders);
    fixture.componentRef.setInput('aiEnabled', true);
    fixture.componentRef.setInput('items', [
      {
        kind: 'application',
        label: 'Food Primary',
        detail: 'Awaiting documents from you',
        href: '/applications/new/food-primary',
      },
      {
        kind: 'notices',
        label: 'Unread notices',
        detail: '2 unread notices in your inbox',
        href: '/notices',
      },
    ]);
    fixture.detectChanges();
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Action needed: Food Primary');
    expect(el.textContent).toContain('You have 2 unread notices');
    [...el.querySelectorAll('button')]
      .find((b) => b.textContent?.includes('Rewrite with AI'))!
      .click();
    fixture.detectChanges();
    expect((globalThis.fetch as ReturnType<typeof vi.fn>).mock.calls).toHaveLength(0);
  });

  it('shows the all caught up state with no items', async () => {
    const fixture = TestBed.createComponent(SmartReminders);
    fixture.componentRef.setInput('items', []);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain("You're all caught up");
  });
});
