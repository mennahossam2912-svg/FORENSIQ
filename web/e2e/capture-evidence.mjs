import { chromium } from '@playwright/test';
import fs from 'fs';
import path from 'path';

const base = process.env.E2E_BASE_URL ?? 'http://127.0.0.1:5173';
const out = path.resolve('../docs/ui-screenshots');
const password = process.env.E2E_PASSWORD ?? 'ForensIQ!Demo2026';

async function go(page, url) {
  await page.goto(url, { waitUntil: 'domcontentloaded', timeout: 30000 });
}

async function forceTheme(page, theme) {
  await page.evaluate((value) => {
    const keys = [];
    for (let index = 0; index < localStorage.length; index += 1) {
      const key = localStorage.key(index);
      if (key && key.startsWith('forensiq.theme')) keys.push(key);
    }
    for (const key of keys) localStorage.setItem(key, value);
    localStorage.setItem('forensiq.theme', value);
    document.documentElement.dataset.theme = value;
  }, theme);
  await page.waitForTimeout(400);
}

async function shot(page, name) {
  await page.screenshot({ path: path.join(out, name), fullPage: false });
  console.log('shot', name);
}

async function ensureEvidence(page) {
  await go(page, `${base}/evidence`);
  await expectEvidenceTable(page);
  const caseSelect = page.getByLabel('Case', { exact: true });
  await caseSelect.waitFor({ timeout: 20000 });
  const optionCount = await caseSelect.locator('option').count();
  const caseValue =
    optionCount > 1
      ? ((await caseSelect.locator('option').nth(1).getAttribute('value')) ?? '')
      : ((await caseSelect.locator('option').first().getAttribute('value')) ?? '');
  const links = page.getByRole('link', { name: /^EVO-\d+$/ });
  if ((await links.count()) === 0) {
    await go(page, `${base}/evidence/upload?caseId=${caseValue}`);
    const uploadCase = page.locator('#evidence-case');
    await uploadCase.selectOption(caseValue);
    await page.locator('#evidence-file').setInputFiles({
      name: 'capture-sample.mem',
      mimeType: 'application/octet-stream',
      buffer: Buffer.from('ForensIQ screenshot capture evidence'),
    });
    await page.getByRole('button', { name: /confirm & upload/i }).click();
    await page.getByTestId('server-sha256').waitFor({ timeout: 30000 });
    await go(page, `${base}/evidence?caseId=${caseValue}`);
    await expectEvidenceTable(page);
  }
  const firstLink = page.getByRole('link', { name: /^EVO-\d+$/ }).first();
  const href = await firstLink.getAttribute('href');
  return { caseId: caseValue, evidencePath: href ?? '/evidence' };
}

async function expectEvidenceTable(page) {
  await page.getByRole('table', { name: 'Evidence' }).waitFor({ timeout: 20000 });
  await page.waitForTimeout(600);
}

(async () => {
  fs.mkdirSync(out, { recursive: true });
  const browser = await chromium.launch({
    executablePath: process.env.PLAYWRIGHT_CHROME ?? 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
    headless: true,
  });
  const context = await browser.newContext({ viewport: { width: 1440, height: 1024 } });
  const page = await context.newPage();

  await go(page, `${base}/login`);
  await page.locator('#email').fill('supervisor@forensiq.local');
  await page.locator('#password').fill(password);
  await page.getByRole('button', { name: /^sign in$/i }).click();
  await page.waitForURL('**/dashboard', { timeout: 20000 });

  const { caseId, evidencePath } = await ensureEvidence(page);

  for (const [theme, suffix] of [['dark', ''], ['light', '-light']]) {
    await forceTheme(page, theme);
    await go(page, `${base}/evidence?caseId=${caseId}`);
    await expectEvidenceTable(page);
    await forceTheme(page, theme);
    await shot(page, `10-evidence-list${suffix}.png`);

    await go(page, `${base}/evidence/upload?caseId=${caseId}`);
    await page.getByRole('heading', { name: 'Upload Forensic Evidence' }).waitFor({ timeout: 20000 });
    await forceTheme(page, theme);
    await shot(page, `11-evidence-upload${suffix}.png`);

    await go(page, `${base}${evidencePath}`);
    await page.getByRole('heading', { name: 'Evidence Details' }).waitFor({ timeout: 20000 });
    await forceTheme(page, theme);
    await shot(page, `12-evidence-details${suffix}.png`);
  }

  await browser.close();
  console.log('done');
})().catch((error) => {
  console.error(error);
  process.exit(1);
});
