import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { SessionProvider } from '@core/session/session-provider';
import { ReferenceDataRepository } from '@data-access/repositories/reference-data/reference-data.repository';
import { AssistantLauncher } from './assistant-launcher';

describe('AssistantLauncher', () => {
  it.each([
    { aiAssistant: true, signedIn: true, shows: true },
    { aiAssistant: false, signedIn: true, shows: false },
    { aiAssistant: true, signedIn: false, shows: false },
  ])('flag $aiAssistant and session $signedIn: shows $shows', async (c) => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        {
          provide: ReferenceDataRepository,
          useValue: { featureFlags: () => Promise.resolve({ aiAssistant: c.aiAssistant }) },
        },
      ],
    });
    const fixture = TestBed.createComponent(AssistantLauncher);
    await fixture.whenStable();
    if (c.signedIn) {
      TestBed.inject(SessionProvider).login({ role: 'licensee' } as never);
    }
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).querySelector('button') !== null).toBe(c.shows);
  });
});
