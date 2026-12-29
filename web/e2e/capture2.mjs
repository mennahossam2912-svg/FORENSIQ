import { chromium } from '@playwright/test';
import fs from 'fs';
import path from 'path';

const base = 'http://127.0.0.1:5173';
const out = path.resolve('../docs/ui-screenshots');
const pass = process.env.E2E_PASSWORD ?? 'ForensIQ!Demo2026';

async function shot(page, name) {
  await page.screenshot({ path: path.join(out, name), fullPage: false });
  console.log('shot', name);
}
async function go(page, url) {
  await page.goto(url, { waitUntil: 'domcontentloaded', timeout: 30000 });
  await page.waitForTimeout(1200);
}
async function setLight(page) {
  await page.evaluate(() => {
    const keys=[]; for(let i=0;i<localStorage.length;i++){const k=localStorage.key(i); if(k&&k.startsWith('forensiq.theme')) keys.push(k);} 
    for(const k of keys) localStorage.setItem(k,'light'); localStorage.setItem('forensiq.theme','light'); document.documentElement.dataset.theme='light';
  });
  await page.waitForTimeout(400);
}

(async () => {
  fs.mkdirSync(out, { recursive: true });
  const browser = await chromium.launch({ executablePath: 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', headless: true });
  const ctx = await browser.newContext({ viewport: { width: 1440, height: 1024 } });
  const page = await ctx.newPage();

  // Login dark
  await go(page, base + '/login');
  await page.locator('#email').fill('supervisor@forensiq.local');
  await page.locator('#password').fill(pass);
  await page.getByRole('button', { name: /^sign in$/i }).click();
  await page.waitForURL('**/dashboard', { timeout: 20000 });
  await page.waitForTimeout(1500);
  await shot(page, '05-dashboard.png');

  await go(page, base + '/cases'); await page.waitForTimeout(1000); await shot(page, '06-cases.png');
  await go(page, base + '/cases/new'); await page.waitForTimeout(1000); await shot(page, '07-create-case.png');
  await go(page, base + '/cases'); await page.waitForTimeout(1000);
  await page.locator('table tbody tr').nth(1).click();
  await page.waitForURL(/\/cases\/\d+/, { timeout: 15000 }); await page.waitForTimeout(1200);
  await shot(page, '08-case-details.png');
  const caseId = page.url().match(/\/cases\/(\d+)/)?.[1];
  await go(page, `${base}/cases/${caseId}/assign`); await page.waitForTimeout(1000);
  await shot(page, '09-assign-investigator.png');

  // Light - public
  await go(page, base + '/'); await setLight(page); await shot(page, '01-landing-light.png');
  await go(page, base + '/login'); await setLight(page); await shot(page, '02-login-light.png');
  // login in light
  await page.locator('#email').fill('supervisor@forensiq.local');
  await page.locator('#password').fill(pass);
  await page.getByRole('button', { name: /^sign in$/i }).click();
  await page.waitForURL('**/dashboard', { timeout: 20000 }); await page.waitForTimeout(1200); await setLight(page); await shot(page, '05-dashboard-light.png');

  await go(page, base + '/register'); await setLight(page); await shot(page, '03-register-light.png');
  await go(page, base + '/forgot-password'); await setLight(page); await shot(page, '04-forgot-password-light.png');
  await go(page, base + '/reset-password?token=demo-token'); await setLight(page); await shot(page, '04b-reset-password-light.png');
  await go(page, base + '/cases'); await page.waitForTimeout(1000); await setLight(page); await shot(page, '06-cases-light.png');
  await go(page, base + '/cases/new'); await page.waitForTimeout(1000); await setLight(page); await shot(page, '07-create-case-light.png');
  await go(page, `${base}/cases/${caseId}`); await page.waitForTimeout(1000); await setLight(page); await shot(page, '08-case-details-light.png');
  await go(page, `${base}/cases/${caseId}/assign`); await page.waitForTimeout(1000); await setLight(page); await shot(page, '09-assign-investigator-light.png');

  await browser.close();
  console.log('done');
})().catch(e => { console.error(e); process.exit(1); });
