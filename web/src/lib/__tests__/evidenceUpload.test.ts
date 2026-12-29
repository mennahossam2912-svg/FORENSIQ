import { describe, expect, it } from 'vitest'
import {
  calculateChunks,
  expectedChunkSize,
  getUploadPolicy,
  nextChunkIndex,
  normalizeExtension,
  validateEvidenceFile,
} from '../evidenceUpload'

describe('evidence upload policy', () => {
  it('uses the documented safe defaults', () => {
    const policy = getUploadPolicy({} as unknown as ImportMetaEnv)
    expect(policy.chunkSizeBytes).toBe(4 * 1024 * 1024)
    expect(policy.allowedExtensions).toEqual(['.raw', '.vmem', '.dmp', '.mem'])
  })

  it('accepts explicit build-time limits and ignores unsafe values', () => {
    const valid = getUploadPolicy({
      VITE_EVIDENCE_CHUNK_SIZE_BYTES: '1048576',
      VITE_EVIDENCE_ALLOWED_EXTENSIONS: '.dmp, .raw',
    } as unknown as ImportMetaEnv)
    expect(valid.chunkSizeBytes).toBe(1048576)
    expect(valid.allowedExtensions).toEqual(['.dmp', '.raw'])

    const invalid = getUploadPolicy({
      VITE_EVIDENCE_CHUNK_SIZE_BYTES: '999999999',
    } as unknown as ImportMetaEnv)
    expect(invalid.chunkSizeBytes).toBe(4 * 1024 * 1024)
  })
})

describe('evidence file validation', () => {
  const policy = getUploadPolicy({} as ImportMetaEnv)

  it('rejects empty and unsupported files', () => {
    expect(validateEvidenceFile(new File([], 'empty.raw'), policy)).toMatch(/empty/i)
    expect(validateEvidenceFile(new File(['x'], 'payload.exe'), policy)).toMatch(/Unsupported/i)
  })

  it('normalizes extensions case-insensitively', () => {
    expect(normalizeExtension('DUMP.RAW')).toBe('.raw')
    expect(validateEvidenceFile(new File(['x'], 'DUMP.RAW'), policy)).toBeNull()
  })
})

describe('chunk math', () => {
  it('calculates exact final chunk length', () => {
    expect(calculateChunks(10, 6)).toBe(2)
    expect(expectedChunkSize(10, 6, 0, 2)).toBe(6)
    expect(expectedChunkSize(10, 6, 1, 2)).toBe(4)
    expect(expectedChunkSize(10, 6, 2, 2)).toBe(0)
  })

  it('derives the next index from server-accepted chunks', () => {
    expect(nextChunkIndex([])).toBe(0)
    expect(nextChunkIndex([0, 1])).toBe(2)
    expect(nextChunkIndex([0, 2])).toBe(1)
    expect(nextChunkIndex([1])).toBe(0)
  })
})
