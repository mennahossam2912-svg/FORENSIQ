import { useMemo } from 'react'
import { useTheme } from '../theme/ThemeProvider'

function readRgb(variable: string): string {
  if (typeof window === 'undefined') {
    return 'rgb(163 163 163)'
  }
  const raw = getComputedStyle(document.documentElement).getPropertyValue(variable).trim()
  return raw ? `rgb(${raw})` : 'rgb(163 163 163)'
}

export interface ChartColors {
  accent: string
  muted: string
  line: string
  success: string
  critical: string
  high: string
  medium: string
  low: string
}

/**
 * Resolve the semantic tokens into concrete colours for SVG chart primitives. Reading the CSS
 * variables (instead of hardcoding hex) keeps charts on the exact same palette as the UI and makes
 * them follow the theme toggle.
 */
export function useChartColors(): ChartColors {
  const { theme } = useTheme()

  // `theme` is intentionally referenced so chart colours recompute after the CSS variables swap.
  return useMemo(() => {
    void theme
    return {
      accent: readRgb('--c-accent'),
      muted: readRgb('--c-muted'),
      line: readRgb('--c-line'),
      success: readRgb('--c-success'),
      critical: readRgb('--c-critical'),
      high: readRgb('--c-high'),
      medium: readRgb('--c-medium'),
      low: readRgb('--c-low'),
    }
  }, [theme])
}
