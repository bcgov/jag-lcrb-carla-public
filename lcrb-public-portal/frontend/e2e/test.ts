import { expect, test as base } from '@playwright/test';

// Fails any test in which the Content Security Policy blocks something. Import `test` from here, not from Playwright.
export const test = base.extend<{ cspGuard: void }>({
  cspGuard: [
    async ({ page }, use) => {
      const blocked: string[] = [];
      page.on('console', (message) => {
        if (message.text().includes('Content Security Policy')) {
          blocked.push(message.text());
        }
      });
      await use();
      expect(blocked, 'blocked by the Content Security Policy').toEqual([]);
    },
    { auto: true },
  ],
});

export { expect };
