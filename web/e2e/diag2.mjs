import { chromium } from '@playwright/test';
(async () => {
  const browser = await chromium.launch({ executablePath: 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', headless: true });
  const context = await browser.newContext({ viewport: { width: 1440, height: 1024 } });
  const page = await context.newPage();
  page.on('requestfailed', req => console.log('REQFAIL', req.method(), req.url(), req.failure()?.errorText));
  page.on('response', async res => {
    if (res.url().includes('/api/') && res.status() >= 400) {
      let body = '';
      try { body = await res.text(); } catch {}
      console.log('HTTPERR', res.status(), res.request().method(), res.url(), body.slice(0, 300));
    }
  });
  await page.goto('http://127.0.0.1:5173/login');
  await page.locator('#email').fill('supervisor@forensiq.local');
  await page.locator('#password').fill('ForensIQ!Demo2026');
  await page.getByRole('button', { name: /^sign in$/i }).click();
  await page.waitForURL('**/dashboard', { timeout: 15000 });
  await page.goto('http://127.0.0.1:5173/cases/new');
  await page.waitForTimeout(4000);
  console.log('--- cookies ---');
  for (const c of await context.cookies()) console.log(c.name, c.path, c.domain);
  await browser.close();
})().catch(e => { console.error(e); process.exit(1); });
