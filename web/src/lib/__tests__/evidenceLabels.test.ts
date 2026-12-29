import { describe, expect, it } from 'vitest'
import {
  deletionOutcomeLabels,
  evidenceStatusLabels,
  rawDumpAbsent,
  rawDumpUsable,
} from '../labels'

describe('evidence status labels', () => {
  it('maps stored states to the documented UI labels', () => {
    expect(evidenceStatusLabels[0]).toBe('Uploading')
    expect(evidenceStatusLabels[1]).toBe('Uploading')
    expect(evidenceStatusLabels[2]).toBe('Uploaded')
    expect(evidenceStatusLabels[3]).toBe('Uploaded')
    expect(evidenceStatusLabels[4]).toBe('Failed')
    expect(evidenceStatusLabels[5]).toBe('Deleted')
    expect(evidenceStatusLabels[6]).toBe('Failed')
  })
})

describe('raw dump honesty helpers', () => {
  it('treats only confirmed deletion or no bytes as absent', () => {
    expect(rawDumpAbsent(1, true)).toBe(true)
    expect(rawDumpAbsent(0, false)).toBe(true)
    expect(rawDumpAbsent(2, true)).toBe(false)
    expect(rawDumpAbsent(3, true)).toBe(false)
    expect(rawDumpAbsent(0, true)).toBe(false)
  })

  it('allows download only for a retained, not-deleted image', () => {
    expect(rawDumpUsable(0, true)).toBe(true)
    expect(rawDumpUsable(1, true)).toBe(false)
    expect(rawDumpUsable(0, false)).toBe(false)
  })

  it('does not imply secure overwrite in deletion labels', () => {
    for (const label of Object.values(deletionOutcomeLabels)) {
      expect(label.toLowerCase()).not.toContain('secure')
      expect(label.toLowerCase()).not.toContain('wipe')
    }
  })
})
