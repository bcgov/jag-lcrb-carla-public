import AxeBuilder from '@axe-core/playwright';
import type { Page } from '@playwright/test';
import { expect, test } from './test';

const FORM = `${process.env['COMPONENT_PAGE_URL'] ?? 'http://component-page:8080'}/#form`;

test.use({ contextOptions: { reducedMotion: 'reduce' }, timezoneId: 'America/Vancouver' });

const step = (page: Page, name: string) => page.getByRole('group', { name });
const next = (page: Page) => page.getByRole('button', { name: 'Next', exact: true }).click();

const check = async (page: Page) => {
  const { violations } = await new AxeBuilder({ page })
    .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
    .analyze();
  expect(violations.flatMap((v) => v.nodes.map((n) => `${v.id}: ${n.target.join(' ')}`))).toEqual(
    [],
  );
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth - innerWidth),
  ).toBeLessThanOrEqual(0);
};

/** The date of today in the time zone of the browser. */
const today = (page: Page) => page.evaluate(() => new Date().toLocaleDateString('en-CA'));

for (const { name, width, large } of [
  { name: 'on a desktop', width: 1280, large: false },
  { name: 'at 320 px', width: 320, large: false },
  { name: 'at 200% text size', width: 1280, large: true },
]) {
  test(`a user completes the form ${name}, with no violations`, async ({ page }) => {
    await page.setViewportSize({ width, height: 800 });
    if (large) {
      const settings = await page.context().newCDPSession(page);
      await settings.send('Page.setFontSizes', { fontSizes: { standard: 32, fixed: 26 } });
    }
    await page.goto(FORM);
    await expect(page.getByRole('region', { name: 'Terms and conditions' })).toBeVisible();
    await next(page);
    await expect(page.getByRole('alert').getByText('1 field needs')).toBeVisible();
    await check(page);
    await page.getByRole('checkbox', { name: /I have read/ }).click();
    await next(page);

    await expect(step(page, 'Step 2 of 6: Establishment')).toBeFocused();
    await expect(page.getByLabel('Legal name')).toHaveValue('Harbour Hospitality Ltd.');
    await expect(page.getByLabel('Legal name')).not.toBeEditable();
    await page.getByRole('combobox', { name: 'Licence number' }).click();
    await page.getByRole('option', { name: /Harbour Bistro/ }).click();
    await expect(page.getByLabel('Establishment name')).toHaveValue('Harbour Bistro');
    await page.getByRole('combobox', { name: 'Province' }).click();
    await page.getByRole('option', { name: 'British Columbia' }).click();
    await page.getByLabel('Postal code').fill('90210');
    await page.getByLabel('Number of guests').fill('40');
    await expect(page.getByText('Enter a valid postal code')).toBeVisible();
    await check(page);
    await page.getByLabel('Postal code').fill('V8W 9V1');
    await next(page);

    await page.getByLabel('Start date').fill(await today(page));
    await expect(page.getByText('A review can take 30 days.')).toBeVisible();
    await page.getByLabel('Opening time').fill('18:00');
    await page.getByRole('checkbox', { name: 'Beer' }).click();
    await expect(page.getByLabel('Security plan')).toHaveCount(0);
    await page.getByRole('radio', { name: 'Yes' }).click();
    await page.getByLabel('Security plan').fill('Two guards');
    await check(page);
    await next(page);

    const files = page.getByLabel('Floor plan', { exact: true });
    await files.setInputFiles([
      { name: 'plan.pdf', mimeType: 'application/pdf', buffer: Buffer.from('x') },
      { name: 'plan.exe', mimeType: 'application/x-msdownload', buffer: Buffer.from('x') },
    ]);
    await expect(page.getByText('plan.exe: this file type is not accepted.')).toBeVisible();
    await expect(page.getByText('Uploading…')).toBeVisible();
    await expect(page.getByText('Uploading…')).toHaveCount(0);
    await check(page);
    await page.getByRole('button', { name: 'Remove plan.pdf' }).click();
    await expect(files).toBeFocused();
    await next(page);
    await expect(page.getByRole('alert').getByText('1 field needs')).toBeVisible();
    await check(page);
    await files.setInputFiles({
      name: 'plan.png',
      mimeType: 'image/png',
      buffer: Buffer.from('x'),
    });
    await expect(page.getByText('Uploading…')).toBeVisible();
    await expect(page.getByText('Uploading…')).toHaveCount(0);
    await next(page);

    await page.getByLabel('Phone number').fill('250 555 0100');
    await page.getByLabel('Email').fill('sample@example.com');
    await check(page);
    await next(page);

    await expect(
      page.getByRole('definition').filter({ hasText: 'British Columbia' }),
    ).toBeVisible();
    await check(page);
    for (const box of [/I confirm/, /I understand/]) {
      await page.getByRole('checkbox', { name: box }).click();
    }
    await page.getByRole('button', { name: 'Submit Application' }).click();
    await expect(page.locator('#sent')).toContainText('"securityPlan": "Two guards"');
    await expect(page.locator('#sent')).toContainText('"name": "plan.png"');
  });
}

test('a jump to the review step stops at the first step with an error', async ({ page }) => {
  await page.goto(FORM);
  await page.getByRole('checkbox', { name: /I have read/ }).click();
  await page.getByRole('button', { name: 'Review & Submit' }).click();
  await expect(step(page, 'Step 2 of 6: Establishment')).toBeFocused();
  const list = page.getByRole('alert').filter({ hasText: '4 fields need' });
  await list.getByRole('button', { name: 'Province' }).click();
  await expect(page.getByRole('combobox', { name: 'Province' })).toBeFocused();
});

test('the help opens with the keyboard, and has the assistant button', async ({ page }) => {
  await page.goto(FORM);
  await page.getByRole('checkbox', { name: /I have read/ }).click();
  await next(page);
  await page.getByRole('combobox', { name: 'Licence number' }).click();
  await page.getByRole('option', { name: /Harbour Bistro/ }).click();
  await page.getByRole('combobox', { name: 'Province' }).click();
  await page.getByRole('option', { name: 'Alberta' }).click();
  await page.getByLabel('Postal code').fill('V8W 9V1');
  await next(page);
  await page.getByRole('button', { name: /^What does "Will you have security/ }).focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('button', { name: 'Ask the assistant about this' })).toBeVisible();
  await check(page);
  await page.keyboard.press('Escape');
  await expect(page.getByRole('button', { name: /^What does/ })).toBeFocused();
});
