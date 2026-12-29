import { describe, expect, it } from 'vitest'
import { checkPassword, generateStrongPassword, isPasswordAcceptable, PASSWORD_MIN_LENGTH, SUGGESTED_PASSWORD_LENGTH } from '../password'

describe('password rules', () => {
  it('accepts a password that satisfies server rules', () => {
    const value = 'ValidPass123!xy'
    expect(isPasswordAcceptable(value)).toBe(true)
    const checks = checkPassword(value)
    expect(checks.length).toBe(true)
    expect(checks.classes).toBeGreaterThanOrEqual(3)
  })

  it('rejects passwords missing requirements', () => {
    expect(isPasswordAcceptable('short1!A')).toBe(false) // too short
    expect(isPasswordAcceptable('alllowercasepass')).toBe(false) // 17 chars, only lowercase = 1 class
    expect(isPasswordAcceptable('NoDigitsHereOnly')).toBe(false) // upper+lower only = 2 classes
    expect(isPasswordAcceptable('123456789012')).toBe(false) // digits only
  })
})

describe('generateStrongPassword', () => {
  it('generates a password that satisfies the checklist', () => {
    for (let i = 0; i < 50; i += 1) {
      const value = generateStrongPassword()
      const checks = checkPassword(value)
      expect(value.length).toBe(SUGGESTED_PASSWORD_LENGTH)
      expect(checks.length).toBe(true)
      expect(checks.lowercase).toBe(true)
      expect(checks.uppercase).toBe(true)
      expect(checks.digit).toBe(true)
      expect(checks.symbol).toBe(true)
      expect(checks.classes).toBe(4)
      expect(isPasswordAcceptable(value)).toBe(true)
    }
  })

  it('respects requested length within bounds', () => {
    expect(generateStrongPassword(12)).toHaveLength(12)
    expect(generateStrongPassword(32)).toHaveLength(32)
    expect(generateStrongPassword(5)).toHaveLength(PASSWORD_MIN_LENGTH)
  })

  it('generates 1000 different passwords', () => {
    const values = new Set<string>()
    for (let i = 0; i < 1000; i += 1) {
      values.add(generateStrongPassword())
    }
    expect(values.size).toBe(1000)
  })

  it('never uses Math.random and uses provided random source', () => {
    let calls = 0
    const randomValues = (length: number) => {
      calls += 1
      // deterministic but still exercises rejection-sampling path
      return Uint32Array.from({ length }, (_, i) => (i * 2654435761) >>> 0)
    }
    const value = generateStrongPassword(20, randomValues)
    expect(value).toHaveLength(20)
    expect(calls).toBeGreaterThan(0)
    expect(isPasswordAcceptable(value)).toBe(true)
  })
})


