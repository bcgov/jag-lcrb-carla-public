import type { Page } from '@playwright/test';
import { expect, test } from './test';

const FLAGS = '**/api/v1/features';

async function openDashboard(page: Page): Promise<void> {
  await page.goto('sign-in');
  await page.getByRole('button', { name: /Sign in as Licensee/ }).click();
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.getByText('Welcome to the LCRB Portal')).toBeVisible();
}

const aiParts = (page: Page) => [
  page.getByRole('button', { name: /^Ask AI/ }),
  page.getByRole('textbox', { name: 'Enter a prompt here' }),
  page.getByRole('button', { name: 'Rewrite with AI' }),
];

test('the flag from the backend shows the AI parts, also after a reload', async ({ page }) => {
  const answer = page.waitForResponse(FLAGS);
  await openDashboard(page);
  expect(await (await answer).json()).toEqual({ aiAssistant: true });
  for (const part of aiParts(page)) {
    await expect(part).toBeVisible();
  }
  await page.reload();
  for (const part of aiParts(page)) {
    await expect(part).toBeVisible();
  }
});

test('a disabled flag hides the AI parts and keeps the reminders', async ({ page }) => {
  await page.route(FLAGS, (route) => route.fulfill({ json: { aiAssistant: false } }));
  await openDashboard(page);
  await expect(page.getByText('Smart reminders')).toBeVisible();
  for (const part of aiParts(page)) {
    await expect(part).toHaveCount(0);
  }
});

test('the portal opens with one message when the flags do not load', async ({ page }) => {
  await page.route(FLAGS, (route) => route.fulfill({ status: 502, body: 'Bad gateway' }));
  const message = page.getByText('The service is not available');
  await page.goto('sign-in');
  await expect(message).toHaveCount(1);
  // The sign-in closes the messages, and a reload tries again.
  await openDashboard(page);
  await page.reload();
  await expect(message).toHaveCount(1);
  await expect(page.getByText('Welcome to the LCRB Portal')).toBeVisible();
  for (const part of aiParts(page)) {
    await expect(part).toHaveCount(0);
  }
});

test('the dashboard does not wait for a late answer', async ({ page }) => {
  let send = () => {};
  const late = new Promise<void>((resolve) => (send = resolve));
  await page.route(FLAGS, async (route) => {
    await late;
    await route.fulfill({ json: { aiAssistant: true } });
  });
  await openDashboard(page);
  await expect(aiParts(page)[0]).toHaveCount(0);
  send();
  for (const part of aiParts(page)) {
    await expect(part).toBeVisible();
  }
});
