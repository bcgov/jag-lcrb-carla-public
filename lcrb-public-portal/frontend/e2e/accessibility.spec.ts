import AxeBuilder from '@axe-core/playwright';
import type { Page } from '@playwright/test';
import { expect, test } from './test';

const COMPONENT_PAGE = process.env['COMPONENT_PAGE_URL'] ?? 'http://component-page:8080';
const WCAG = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'];

const signIn = async (page: Page) => {
  await page.goto('sign-in');
  await page.getByRole('button', { name: /Sign in as Licensee/ }).click();
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.getByText('Recent Activity')).toBeVisible();
};

const PAGES: Record<string, (page: Page) => Promise<unknown>> = {
  'sign-in': (page) => page.goto('sign-in'),
  'sign-in form': async (page) => {
    await page.goto('sign-in');
    await page.getByRole('button', { name: /Sign in as Licensee/ }).click();
  },
  dashboard: signIn,
  'not found': (page) => page.goto('no-such-page'),
  components: (page) => page.goto(COMPONENT_PAGE),
  'sample form': (page) => page.goto(`${COMPONENT_PAGE}/#form`),
};

const expectNoViolations = async (page: Page) => {
  const { violations } = await new AxeBuilder({ page }).withTags(WCAG).analyze();
  const found = violations.flatMap((v) => v.nodes.map((n) => `${v.id}: ${n.target.join(' ')}`));
  expect(found).toEqual([]);
};

const expectNoSidewaysScroll = async (page: Page) =>
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth - innerWidth),
  ).toBeLessThanOrEqual(0);

test.use({ contextOptions: { reducedMotion: 'reduce' } });

for (const [name, open] of Object.entries(PAGES)) {
  test(`${name}: no WCAG 2.1 A or AA violations, in normal and high contrast`, async ({ page }) => {
    await open(page);
    await expect(page.locator('h1').first()).toBeVisible();
    await expectNoViolations(page);
    await page.evaluate(() => document.documentElement.classList.add('high-contrast'));
    await expectNoViolations(page);
  });

  for (const width of [320, 768]) {
    test(`${name}: fits a ${width} px screen`, async ({ page }) => {
      await page.setViewportSize({ width, height: 800 });
      await open(page);
      await expect(page.locator('h1').first()).toBeVisible();
      await expectNoSidewaysScroll(page);
    });
  }

  test(`${name}: fits at 200% browser text size`, async ({ page }) => {
    const browserSettings = await page.context().newCDPSession(page);
    await browserSettings.send('Page.setFontSizes', { fontSizes: { standard: 32, fixed: 26 } });
    await open(page);
    const title = page.locator('h1').first();
    await expect(title).toBeVisible();
    expect(await page.evaluate(() => getComputedStyle(document.documentElement).fontSize)).toBe(
      '32px',
    );
    await expectNoSidewaysScroll(page);
  });
}

test('open lists, dialogs and tooltips have no violations', async ({ page }) => {
  await page.goto(COMPONENT_PAGE);
  await page.getByLabel('Licence type').click();
  await expect(page.getByRole('listbox', { name: 'Licence type' })).toBeVisible();
  await expectNoViolations(page);
  await page.keyboard.press('Escape');

  await page.getByRole('button', { name: 'Open dialog' }).click();
  await expect(page.getByRole('dialog', { name: 'Add a contact' })).toBeVisible();
  await expectNoViolations(page);
  await page.keyboard.press('Escape');

  await page.getByRole('button', { name: 'Open alert dialog' }).click();
  await expect(page.getByRole('alertdialog', { name: 'Cancel the application?' })).toBeVisible();
  await expectNoViolations(page);
  await page.getByRole('button', { name: 'Keep' }).click();

  await expect(page.getByRole('button', { name: 'Open alert dialog' })).toBeFocused();
  await page.keyboard.press('Tab');
  await expect(page.getByRole('tooltip')).toBeVisible();
  await expectNoViolations(page);
});

test('the open notification list has no violations', async ({ page }) => {
  await signIn(page);
  await page.getByRole('button', { name: /^Notifications/ }).click();
  await expect(page.locator('[data-slot=popover-content]')).toBeVisible();
  await expectNoViolations(page);
});

test('the open header menus have no violations', async ({ page }) => {
  await signIn(page);
  await expect(page.getByRole('link', { name: 'Dashboard' })).toHaveAttribute(
    'aria-current',
    'page',
  );
  for (const [button, item] of [
    ['Matt Harding', 'Account Settings'],
    ['Compliance', 'Receipts'],
  ]) {
    await page.getByRole('button', { name: button }).click();
    await expect(page.getByRole('menuitem', { name: item })).toBeVisible();
    await expectNoViolations(page);
    await page.keyboard.press('Escape');
  }
});

test('the phone menu is a named dialog, scrolls to its end and has no violations', async ({
  page,
}) => {
  await page.setViewportSize({ width: 320, height: 500 });
  await signIn(page);
  await page.getByRole('button', { name: 'Open menu' }).click();
  const menu = page.getByRole('dialog', { name: 'Menu' });
  await expect(menu.getByRole('link', { name: 'Dashboard' })).toHaveAttribute(
    'aria-current',
    'page',
  );
  await expectNoViolations(page);
  const signOut = menu.getByRole('button', { name: 'Sign Out' });
  await signOut.scrollIntoViewIfNeeded();
  await expect(signOut).toBeInViewport({ ratio: 1 });
});

test('the select works with the keyboard only', async ({ page }) => {
  await page.goto(COMPONENT_PAGE);
  const select = page.getByLabel('Licence type');
  await select.focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('option', { name: 'Food Primary' })).toBeFocused();
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  await expect(select).toHaveText('Liquor Primary');
  await expect(select).toBeFocused();
});

test('a tooltip stays open for the keyboard focus, and a click does not keep it open', async ({
  page,
}) => {
  await page.goto(COMPONENT_PAGE);
  const fees = page.getByRole('button', { name: 'Fees' });
  const tooltip = page.getByRole('tooltip');
  await page.getByRole('button', { name: 'Open alert dialog' }).focus();
  await page.keyboard.press('Tab');
  await expect(fees).toBeFocused();
  await expect(tooltip).toBeVisible();
  await fees.hover();
  await page.mouse.move(0, 0);
  await page.waitForTimeout(400);
  await expect(tooltip).toBeVisible();
  await page.keyboard.press('Shift+Tab');
  await expect(tooltip).toHaveCount(0);

  await fees.click();
  await page.mouse.move(0, 0);
  await expect(fees).toBeFocused();
  await expect(tooltip).toHaveCount(0);
});

test('an open select shows all options when there is room', async ({ page }) => {
  await page.goto(COMPONENT_PAGE);
  await page.getByLabel('Licence type').click();
  for (const name of ['Food Primary', 'Liquor Primary', 'Cannabis Retail Store']) {
    await expect(page.getByRole('option', { name })).toBeInViewport({ ratio: 1 });
  }
});

test('Tab leaves an open select in one step', async ({ page }) => {
  await page.goto(COMPONENT_PAGE);
  const select = page.getByLabel('Licence type');
  for (const [key, next] of [
    ['Tab', '#checkbox-default'],
    ['Shift+Tab', '#textarea-error'],
  ]) {
    await select.focus();
    await page.keyboard.press('Enter');
    await expect(page.getByRole('option', { name: 'Food Primary' })).toBeFocused();
    await page.keyboard.press(key);
    await expect(page.locator(next)).toBeFocused();
    await expect(page.getByRole('listbox')).toHaveCount(0);
  }
});

test('the accessibility bar changes the text size and the contrast, and keeps them', async ({
  page,
}) => {
  await page.goto('sign-in');
  const rootSize = () =>
    page.evaluate(() => parseFloat(getComputedStyle(document.documentElement).fontSize));
  await page.getByRole('button', { name: 'Increase text size' }).click();
  await page.getByRole('button', { name: 'High contrast' }).click();
  await expect.poll(rootSize).toBe(18);
  await expect(page.locator('html')).toHaveClass(/high-contrast/);
  await page.reload();
  await expect.poll(rootSize).toBe(18);
  await expect(page.locator('html')).toHaveClass(/high-contrast/);
  await page.getByRole('button', { name: 'Reset text size' }).click();
  await expect.poll(rootSize).toBe(16);
});

test('the text shows in BC Sans, from the portal itself', async ({ page, baseURL }) => {
  const fonts: string[] = [];
  page.on('response', (response) => {
    if (response.ok() && response.url().endsWith('.woff2')) {
      fonts.push(response.url());
    }
  });
  await page.goto('sign-in');
  await page.evaluate(() => document.fonts.ready);
  const loaded = await page.evaluate(() =>
    [...document.fonts].filter((f) => f.status === 'loaded').map((f) => f.family.replace(/"/g, '')),
  );
  expect(loaded).toContain('BC Sans');
  expect(fonts.length).toBeGreaterThan(0);
  expect(fonts.filter((url) => !url.startsWith(baseURL!))).toEqual([]);
});
