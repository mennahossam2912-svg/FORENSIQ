import type { ProblemDetails } from '../types/api'

/**
 * Return validation messages keyed by lower-case field name. ASP.NET model-state keys may be
 * PascalCase ("Email") while the client uses camelCase, so comparisons are case-insensitive.
 */
export function fieldErrors(problem: ProblemDetails | undefined): Record<string, string> {
  const result: Record<string, string> = {}
  if (!problem?.errors) {
    return result
  }

  for (const [field, messages] of Object.entries(problem.errors)) {
    if (messages.length > 0) {
      result[field.toLowerCase()] = messages[0]
    }
  }

  return result
}

export function fieldError(
  problem: ProblemDetails | undefined,
  field: string,
): string | undefined {
  return fieldErrors(problem)[field.toLowerCase()]
}
