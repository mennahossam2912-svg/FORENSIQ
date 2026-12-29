import { test, expect, type Page } from '@playwright/test'

const supervisor = {
  email: 'supervisor@forensiq.local',
  password: process.env.E2E_PASSWORD ?? 'ForensIQ!Demo2026',
}

async function login(page: Page) {
  await page.goto('/login')
  await page.locator('#email').fill(supervisor.email)
  await page.locator('#password').fill(supervisor.password)
  await page.getByRole('button', { name: /^sign in$/i }).click()
  await expect(page).toHaveURL(/\/dashboard/, { timeout: 20000 })
  await expect(page.getByRole('heading', { name: /Welcome, /i })).toBeVisible()
}

test('seeded supervisor flow: login, dashboard, cases search/filter, create case, case details, assign investigator', async ({
  page,
}) => {
  await login(page)

  // Dashboard shows seeded data
  await expect(page.getByText('Total cases')).toBeVisible()
  await expect(page.getByText('CASE-2026-').first()).toBeVisible({ timeout: 15000 })

  // Cases list + search + filter
  await page.getByRole('link', { name: 'Cases', exact: true }).click()
  await expect(page).toHaveURL(/\/cases/)
  await expect(page.getByRole('table', { name: 'Cases' })).toBeVisible()
  await expect(page.getByText('Unauthorized tooling').first()).toBeVisible({ timeout: 15000 })

  await page.getByLabel('Search cases').fill('phishing')
  await page.getByRole('button', { name: 'Apply' }).click()
  await expect(page).toHaveURL(/search=phishing/)
  await expect(page.getByText(/phishing/i).first()).toBeVisible()
  await expect(page.getByText('Unauthorized tooling')).toHaveCount(0)

  await page.getByLabel('Status').selectOption('0')
  await page.getByRole('button', { name: 'Apply' }).click()
  await expect(page).toHaveURL(/status=0/)

  await page.getByRole('button', { name: 'Clear' }).click()
  await expect(page).toHaveURL(/\/cases$/)
  await expect(page.getByText('Unauthorized tooling').first()).toBeVisible({ timeout: 15000 })

  // Create case (workspace must be loaded from real API)
  await page.getByRole('link', { name: 'New case' }).first().click()
  await expect(page).toHaveURL(/\/cases\/new/)
  const workspace = page.locator('#workspaceId')
  await expect(workspace).toBeVisible({ timeout: 15000 })
  await expect(workspace.locator('option')).not.toHaveCount(0)
  // wait until real workspace options (beyond placeholder) are present
  await expect
    .poll(async () => workspace.locator('option').count(), { timeout: 15000 })
    .toBeGreaterThan(1)
  await workspace.selectOption({ index: 1 })

  const title = `E2E case ${Date.now()}`
  await page.getByLabel('Case title').fill(title)
  await page.getByLabel('Reference number').fill(`E2E-${Date.now()}`)
  await page.getByLabel('Priority').selectOption('2')
  await page.getByLabel('Summary / description').fill('Created by Playwright smoke flow.')
  await page.getByRole('button', { name: /^create case$/i }).click()

  // Case details
  await expect(page).toHaveURL(/\/cases\/\d+/, { timeout: 20000 })
  await expect(page.getByRole('heading', { name: title })).toBeVisible()

  // Assign investigator
  await page.getByRole('link', { name: /Assign investigator/i }).click()
  await expect(page).toHaveURL(/\/assign/)
  const investigator = page.locator('#investigator')
  await expect(investigator).toBeVisible({ timeout: 15000 })
  await expect
    .poll(async () => investigator.locator('option').count(), { timeout: 15000 })
    .toBeGreaterThan(1)
  await investigator.selectOption({ index: 1 })
  await page.getByRole('button', { name: /^Assign investigator$/i }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog).toBeVisible()
  await dialog.getByRole('button', { name: 'Confirm assignment' }).click()
  await expect(page.getByText('Investigator assigned').first()).toBeVisible({ timeout: 15000 })
  await expect(page.getByText('No investigators assigned')).toHaveCount(0)

  // Evidence: real chunked upload through the API, server hash, and list visibility.
  await page.getByRole('link', { name: 'Evidence', exact: true }).first().click()
  await expect(page).toHaveURL(/\/evidence$/)
  await expect(page.getByRole('table', { name: 'Evidence' })).toBeVisible()

  await page.getByRole('link', { name: /Upload Evidence/i }).click()
  await expect(page).toHaveURL(/\/evidence\/upload/)
  const evidenceCase = page.locator('#evidence-case')
  await expect(evidenceCase.locator('option')).not.toHaveCount(0)
  const evidenceCaseValue =
    (await evidenceCase.locator('option').nth(1).getAttribute('value')) ??
    (await evidenceCase.locator('option').first().getAttribute('value')) ??
    ''
  await evidenceCase.selectOption(evidenceCaseValue)

  const evidenceFileName = `e2e-memory-${Date.now()}.mem`
  await page.locator('#evidence-file').setInputFiles({
    name: evidenceFileName,
    mimeType: 'application/octet-stream',
    buffer: Buffer.from('ForensIQ Playwright evidence bytes'),
  })
  await page
    .getByLabel('Evidence Description')
    .fill('Uploaded by the Playwright smoke flow through the real chunk API.')
  await page.getByRole('button', { name: /confirm & upload/i }).click()

  const hash = page.getByTestId('server-sha256')
  await expect(hash).toBeVisible({ timeout: 30000 })
  await expect(hash).toHaveText(/^[a-f0-9]{64}$/)

  await page.getByRole('link', { name: /Return to evidence library/i }).click()
  await expect(page).toHaveURL(/\/evidence\?caseId=\d+/)
  await expect(page.getByText(evidenceFileName)).toBeVisible({ timeout: 15000 })
})
