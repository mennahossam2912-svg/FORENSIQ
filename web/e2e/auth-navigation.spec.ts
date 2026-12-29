import { test, expect, type Page } from '@playwright/test'

// Navigation-level tests for the public auth flows. These do not require the
// ASP.NET Core backend: they verify routing, form rendering and honest
// API-failure handling. Live login/register success is covered by
// supervisor-flow.spec.ts when a backend is available.

async function expectLoginForm(page: Page) {
  await expect(page).toHaveURL(/\/login/)
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
  await expect(page.locator('#email')).toBeVisible()
  await expect(page.locator('#password')).toBeVisible()
  await expect(page.getByRole('button', { name: /^sign in$/i })).toBeVisible()
}

async function expectRegisterForm(page: Page) {
  await expect(page).toHaveURL(/\/register/)
  await expect(page.getByRole('heading', { name: 'Create an account' })).toBeVisible()
  await expect(page.locator('#name')).toBeVisible()
  await expect(page.locator('#email')).toBeVisible()
  await expect(page.getByRole('button', { name: /^create account$/i })).toBeVisible()
}

test('landing hero: Create account navigates to the registration page', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('link', { name: 'Create an account' }).first().click()
  await expectRegisterForm(page)
})

test('landing hero: Sign in navigates to the login page', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('link', { name: 'Sign in' }).first().click()
  await expectLoginForm(page)
})

test('public header nav links reach login and register', async ({ page }) => {
  await page.goto('/')
  await page
    .getByRole('navigation', { name: 'Account' })
    .getByRole('link', { name: 'Sign in' })
    .click()
  await expectLoginForm(page)

  await page.goto('/')
  await page
    .getByRole('navigation', { name: 'Account' })
    .getByRole('link', { name: 'Create account' })
    .click()
  await expectRegisterForm(page)
})

test('login and register pages cross-link correctly', async ({ page }) => {
  await page.goto('/login')
  await page.getByRole('main').getByRole('link', { name: 'Create an account' }).click()
  await expectRegisterForm(page)

  await page.goto('/register')
  await page.getByRole('main').getByRole('link', { name: 'Sign in' }).click()
  await expectLoginForm(page)
})

test('login submit reaches the API layer and reports an honest result', async ({ page }) => {
  await page.goto('/login')
  await page.locator('#email').fill('investigator@forensiq.local')
  await page.locator('#password').fill('Sup3r!Secret')
  await page.getByRole('button', { name: /^sign in$/i }).click()

  // No fake success: the form must surface the real API outcome — an error
  // (bad credentials, rate limit, proxy 502 when the backend is down) or, only
  // if the credentials were genuinely valid, navigation away from /login.
  const alert = page.getByRole('alert')
  const outcome = await Promise.race([
    alert.waitFor({ state: 'visible', timeout: 15000 }).then(() => 'alert' as const),
    page.waitForURL((url) => !url.pathname.endsWith('/login'), { timeout: 15000 }).then(() => 'navigated' as const),
  ]).catch(() => 'timeout' as const)

  expect(outcome).not.toBe('timeout')
  if (outcome === 'alert') {
    await expect(alert).toContainText(
      /request failed|could not be reached|invalid|incorrect|too many|rate/i,
    )
    await expect(page).toHaveURL(/\/login/)
  }
})

test('register submit validates locally then reaches the API layer honestly', async ({ page }) => {
  await page.goto('/register')

  // Empty submit is stopped by client-side validation, never a fake success.
  await page.getByRole('button', { name: /^create account$/i }).click()
  await expect(page.getByText('Enter your full name.')).toBeVisible()

  await page.locator('#name').fill('E2E Investigator')
  await page.locator('#email').fill(`e2e-${Date.now()}@forensiq.local`)
  await page.locator('#password').fill('Sup3r!Secret')
  await page.locator('#confirm').fill('Sup3r!Secret')
  await page.getByRole('button', { name: /^create account$/i }).click()

  // Real backend: either an honest API error alert, or the real accepted-
  // registration state ("Account created" heading + verify-email notice).
  // What must never happen is a silent redirect into the app.
  const alert = page.getByRole('alert')
  const success = page.getByRole('heading', { name: 'Account created' })
  await expect(alert.or(success).first()).toBeVisible({ timeout: 15000 })
  await expect(page).toHaveURL(/\/register/)
})
