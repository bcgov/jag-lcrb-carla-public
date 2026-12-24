import { expect, test } from './test';

// Paths are relative to BASE_URL so the same tests run at / and under a prefix such as /lcrb-sandbox/.

test.beforeEach(async ({ page }) => {
  await page.goto('sign-in');
  await page.evaluate(() => localStorage.clear());
});

test('login shows the role picker for all five roles', async ({ page }) => {
  await page.goto('sign-in');
  await expect(
    page.getByRole('heading', { level: 1, name: 'Sign in to Liquor and Cannabis Licensing' }),
  ).toBeVisible();
  for (const role of ['Licensee', 'SEP Applicant', 'Police', 'Local Government', 'LCRB Staff']) {
    await expect(
      page.getByRole('button', { name: new RegExp(`Sign in as ${role}`) }),
    ).toBeVisible();
  }
});

test('the login page opens from the home address and stays after a reload', async ({ page }) => {
  await page.goto('./');
  await expect(page).toHaveURL(/\/sign-in$/);
  await page.reload();
  await expect(page.getByRole('button', { name: /Sign in as Licensee/ })).toBeVisible();
});

test('signing in as a licensee lands on the dashboard', async ({ page }) => {
  await page.goto('sign-in');
  await page.getByRole('button', { name: /Sign in as Licensee/ }).click();
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page).toHaveURL(/\/dashboard$/);
  await expect(page.getByText('Welcome to the LCRB Portal')).toBeVisible();
  await expect(page.getByText('What would you like to do today?')).toBeVisible();
  await expect(page.getByText('Start a new application')).toBeVisible();
  await expect(page.getByText('Recent Activity')).toBeVisible();

  await page.reload();
  await expect(page.getByText('Welcome to the LCRB Portal')).toBeVisible();
});

test('an unbuilt or unknown route shows Not Found', async ({ page }) => {
  for (const url of ['no-such-page', 'licences']) {
    await page.goto(url);
    await expect(page.getByRole('heading', { name: "We couldn't find that page" })).toBeVisible();
  }
});

test('the notification list scrolls within its height', async ({ page }) => {
  await page.goto('sign-in');
  await page.getByRole('button', { name: /Sign in as Licensee/ }).click();
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await page.getByRole('button', { name: /^Notifications/ }).click();
  const viewport = page.locator('[data-slot=scroll-area-viewport]');
  await expect(viewport).toBeVisible();
  const box = await viewport.evaluate((el) => ({
    client: el.clientHeight,
    scroll: el.scrollHeight,
  }));
  expect(box.client).toBeLessThanOrEqual(384);
  expect(box.scroll).toBeGreaterThan(box.client);
});

test('the skip link moves focus to the main content on every page', async ({ page }) => {
  const skipToMain = async () => {
    await page.keyboard.press('Tab');
    await expect(page.getByRole('link', { name: 'Skip to main content' })).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(page.locator('main#main-content')).toBeFocused();
  };

  await page.goto('no-such-page');
  await skipToMain();

  await page.goto('sign-in');
  await skipToMain();

  await page.getByRole('button', { name: /Sign in as Licensee/ }).click();
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page).toHaveURL(/\/dashboard$/);
  await page.goto('dashboard');
  await skipToMain();
});

test('health and legacy probe paths answer 200', async ({ request }) => {
  for (const path of ['healthz', 'nginx_status']) {
    const response = await request.get(path);
    expect(response.status()).toBe(200);
    expect(await response.text()).toBe('ok');
  }
});

test('/api is proxied to the backend', async ({ request }) => {
  const response = await request.get('api/healthz');
  expect(response.status()).toBe(200);
  expect(response.headers()['content-type']).toContain('application/json');
  // Degraded when the backend runs without Dataverse settings, as in the local containers.
  expect(['Healthy', 'Degraded']).toContain((await response.json()).status);
});

test('every same-origin request on a direct page load stays under the base path', async ({
  page,
  baseURL,
}) => {
  const base = new URL(baseURL!.endsWith('/') ? baseURL! : `${baseURL}/`);
  const failed: string[] = [];
  const outside: string[] = [];
  page.on('response', (response) => {
    const url = new URL(response.url());
    if (url.origin !== base.origin) {
      return;
    }
    if (response.status() >= 400) {
      failed.push(`${response.status()} ${url.pathname}`);
    }
    if (!url.pathname.startsWith(base.pathname)) {
      outside.push(url.pathname);
    }
  });
  await page.goto('sign-in');
  await page.getByRole('button', { name: /Sign in as Licensee/ }).click();
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.getByText('Welcome to the LCRB Portal')).toBeVisible();
  await page.goto('dashboard');
  await expect(page.getByText('Welcome to the LCRB Portal')).toBeVisible();
  const logo = page.locator('img[alt="Government of British Columbia"]').first();
  await expect
    .poll(() => logo.evaluate((img: HTMLImageElement) => img.naturalWidth))
    .toBeGreaterThan(0);
  expect(failed).toEqual([]);
  expect(outside).toEqual([]);
});

test('pages and assets have the security headers', async ({ page, request }) => {
  await page.goto('sign-in');
  const script = await page.locator('script[src]').first().getAttribute('src');
  for (const path of ['sign-in', script!, 'icon.svg']) {
    const headers = (await request.get(path)).headers();
    expect(headers['x-content-type-options']).toBe('nosniff');
    expect(headers['x-frame-options']).toBe('DENY');
    expect(headers['referrer-policy']).toBe('strict-origin-when-cross-origin');
    expect(headers['content-security-policy']).toContain("default-src 'self'");
  }
});

test('/api keeps the headers of the backend, one time each', async ({ request }) => {
  const response = await request.get('api/no-such-path', {
    headers: { 'X-Correlation-Id': 'e2e-1' },
  });
  expect(response.status()).toBe(404);
  expect(await response.json()).toMatchObject({ status: 404, correlationId: 'e2e-1' });
  const values = (name: string) =>
    response
      .headersArray()
      .filter((header) => header.name.toLowerCase() === name)
      .map((header) => header.value);
  expect(values('x-correlation-id')).toEqual(['e2e-1']);
  expect(values('x-content-type-options')).toEqual(['nosniff']);
  expect(values('content-security-policy')).toEqual(["default-src 'none'; frame-ancestors 'none'"]);
});

test('an injected inline script does not run', async ({ browser, baseURL }) => {
  // A page of its own, because the block is expected here.
  const page = await browser.newPage({ baseURL });
  await page.goto('sign-in');
  const ran = await page.evaluate(() => {
    const script = document.createElement('script');
    script.textContent = 'window.injected = true';
    document.body.append(script);
    return 'injected' in window;
  });
  expect(ran).toBe(false);
  await page.close();
});
