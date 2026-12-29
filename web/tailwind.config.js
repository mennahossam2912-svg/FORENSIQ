/** @type {import('tailwindcss').Config} */
export default {
  content: ['./index.html', './src/**/*.{ts,tsx}'],
  theme: {
    extend: {
      colors: {
        base: 'rgb(var(--c-base) / <alpha-value>)',
        surface: 'rgb(var(--c-surface) / <alpha-value>)',
        'surface-2': 'rgb(var(--c-surface-2) / <alpha-value>)',
        line: 'rgb(var(--c-line) / <alpha-value>)',
        ink: 'rgb(var(--c-ink) / <alpha-value>)',
        muted: 'rgb(var(--c-muted) / <alpha-value>)',
        accent: {
          DEFAULT: 'rgb(var(--c-accent) / <alpha-value>)',
          strong: 'rgb(var(--c-accent-strong) / <alpha-value>)',
          ink: 'rgb(var(--c-accent-ink) / <alpha-value>)',
        },
        sidebar: {
          DEFAULT: 'rgb(var(--c-sidebar) / <alpha-value>)',
          ink: 'rgb(var(--c-sidebar-ink) / <alpha-value>)',
          muted: 'rgb(var(--c-sidebar-muted) / <alpha-value>)',
        },
        overlay: 'rgb(var(--c-overlay) / <alpha-value>)',
        status: {
          success: 'rgb(var(--c-success) / <alpha-value>)',
          critical: 'rgb(var(--c-critical) / <alpha-value>)',
          high: 'rgb(var(--c-high) / <alpha-value>)',
          medium: 'rgb(var(--c-medium) / <alpha-value>)',
          low: 'rgb(var(--c-low) / <alpha-value>)',
        },
      },
      fontFamily: {
        sans: [
          'ui-sans-serif',
          'system-ui',
          '-apple-system',
          'Segoe UI',
          'Roboto',
          'Helvetica Neue',
          'Arial',
          'sans-serif',
        ],
        mono: [
          'ui-monospace',
          'Cascadia Code',
          'Consolas',
          'SFMono-Regular',
          'Menlo',
          'monospace',
        ],
      },
      borderRadius: {
        none: '0px',
        sm: '2px',
        DEFAULT: '4px',
        md: '6px',
        lg: '6px',
        xl: '6px',
      },
      spacing: {
        4.5: '1.125rem',
      },
      boxShadow: {
        panel: '0 1px 0 0 rgb(var(--c-line) / 1)',
      },
    },
  },
  plugins: [],
}
