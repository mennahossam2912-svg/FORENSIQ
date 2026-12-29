export const PASSWORD_MIN_LENGTH = 12
export const PASSWORD_MAX_LENGTH = 128
export const SUGGESTED_PASSWORD_LENGTH = 20

export interface PasswordChecks {
  length: boolean
  lowercase: boolean
  uppercase: boolean
  digit: boolean
  symbol: boolean
  classes: number
}

/** Mirrors AuthenticationRules.IsPasswordAcceptable on the server. */
export function checkPassword(password: string): PasswordChecks {
  const checks: PasswordChecks = {
    length: password.length >= PASSWORD_MIN_LENGTH && password.length <= PASSWORD_MAX_LENGTH,
    lowercase: /[a-z]/.test(password),
    uppercase: /[A-Z]/.test(password),
    digit: /[0-9]/.test(password),
    symbol: /[^\p{L}\p{Nd}\s]/u.test(password),
    classes: 0,
  }

  checks.classes =
    Number(checks.lowercase) +
    Number(checks.uppercase) +
    Number(checks.digit) +
    Number(checks.symbol)

  return checks
}

export function isPasswordAcceptable(password: string): boolean {
  const checks = checkPassword(password)
  return checks.length && checks.classes >= 3
}

export type PasswordStrength = 'weak' | 'fair' | 'strong'

export function passwordStrength(password: string): { level: PasswordStrength; label: string } {
  const checks = checkPassword(password)
  if (!password) {
    return { level: 'weak', label: 'Enter a password' }
  }
  // Rule-based: unacceptable passwords are always weak.
  if (!checks.length || checks.classes < 3) {
    return { level: 'weak', label: 'Too weak — does not meet requirements' }
  }
  // Acceptable baseline. "Strong" requires full length headroom and all four classes.
  const strong = password.length >= 16 && checks.classes === 4
  return strong
    ? { level: 'strong', label: 'Strong — meets all requirements' }
    : { level: 'fair', label: 'Fair — meets minimum requirements' }
}

// Character sets exclude look-alikes: O/0, l/1/I, and ambiguous symbols like quotes/backticks.
const LOWER = 'abcdefghjkmnpqrstuvwxyz'
const UPPER = 'ABCDEFGHJKMNPQRSTUVWXYZ'
const DIGITS = '23456789'
const SYMBOLS = '!@#$%^&*_-+=?'
const ALL = LOWER + UPPER + DIGITS + SYMBOLS

function randomIndex(maxExclusive: number, randomValues: (length: number) => Uint32Array): number {
  // Rejection sampling avoids modulo bias.
  const limit = Math.floor(0x100000000 / maxExclusive) * maxExclusive
  let value = 0
  do {
    value = randomValues(1)[0]
  } while (value >= limit)
  return value % maxExclusive
}

function shuffle<T>(items: T[], randomValues: (length: number) => Uint32Array): T[] {
  const result = [...items]
  for (let i = result.length - 1; i > 0; i -= 1) {
    const j = randomIndex(i + 1, randomValues)
    ;[result[i], result[j]] = [result[j], result[i]]
  }
  return result
}

/**
 * Generates a random password using the Web Crypto API.
 * The result always satisfies the same rules as the server checklist.
 * Never uses Math.random; never logs or stores the value.
 */
export function generateStrongPassword(
  length = SUGGESTED_PASSWORD_LENGTH,
  randomValues: (length: number) => Uint32Array = defaultRandomValues,
): string {
  const safeLength = Math.min(PASSWORD_MAX_LENGTH, Math.max(PASSWORD_MIN_LENGTH, Math.floor(length)))
  const required = [LOWER, UPPER, DIGITS, SYMBOLS]

  // Guarantee each class, then fill the rest from the full allowed set.
  const chars: string[] = required.map((set) => set[randomIndex(set.length, randomValues)])
  for (let i = chars.length; i < safeLength; i += 1) {
    chars.push(ALL[randomIndex(ALL.length, randomValues)])
  }

  // Shuffle so required characters don't sit at predictable positions.
  return shuffle(chars, randomValues).join('')
}

function defaultRandomValues(length: number): Uint32Array {
  const values = new Uint32Array(length)
  const cryptoApi = globalThis.crypto
  if (!cryptoApi?.getRandomValues) {
    throw new Error('Secure random generation is unavailable in this browser.')
  }
  cryptoApi.getRandomValues(values)
  return values
}
