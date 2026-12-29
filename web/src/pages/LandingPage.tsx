import { Link } from 'react-router-dom'
import {
  ArrowRight,
  CheckCircle2,
  Fingerprint,
  ListChecks,
  ScanLine,
  ShieldCheck,
  Sparkles,
  Upload,
} from 'lucide-react'

const workflow = [
  { icon: Upload, title: 'Upload memory', body: 'An investigator selects a raw memory image. The server computes SHA-256 while streaming.' },
  { icon: ScanLine, title: 'Forensic analysis', body: 'Volatility plugins run in a controlled pipeline. Each stage reports its real state.' },
  { icon: Fingerprint, title: 'Normalise artifacts', body: 'Processes, connections, modules and handles become traceable artifacts with provenance.' },
  { icon: Sparkles, title: 'Correlate with AI', body: 'The model proposes correlations. Every proposal cites the artifact and evidence it came from.' },
  { icon: ListChecks, title: 'Review findings', body: 'An investigator confirms, rejects or reopens each finding. AI cannot confirm anything.' },
  { icon: ShieldCheck, title: 'Report', body: 'Reports include only reviewed findings by default, with evidence references and review history.' },
]

export function LandingPage() {
  return (
    <div>
      <section className="border-b border-line">
        <div className="mx-auto grid w-full max-w-6xl gap-10 px-4 py-14 sm:px-6 lg:py-20">
          <div>
            <p className="text-[10px] font-semibold uppercase tracking-[0.22em] text-accent">
              AI-assisted memory forensics
            </p>
            <h1 className="mt-3 max-w-2xl text-4xl font-semibold leading-[1.1] tracking-tight text-ink sm:text-5xl">
              Turn raw memory images into reviewable evidence.
            </h1>
            <p className="mt-5 max-w-xl text-base leading-relaxed text-muted">
              ForensIQ organises manual memory-dump analysis: cases, evidence, analysis runs,
              findings and reports in one auditable workspace. Every finding is traced back to the
              artifact and memory image it came from.
            </p>
            <div className="mt-7 flex flex-wrap items-center gap-3">
              <Link
                to="/register"
                className="inline-flex h-10 items-center gap-2 rounded bg-accent px-4 text-sm font-semibold text-accent-ink hover:bg-accent-strong focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
              >
                Create an account
                <ArrowRight className="h-4 w-4" aria-hidden="true" />
              </Link>
              <Link
                to="/login"
                className="inline-flex h-10 items-center rounded border border-line bg-surface px-4 text-sm font-medium text-ink hover:bg-surface-2 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
              >
                Sign in
              </Link>
            </div>
          </div>
        </div>
      </section>

      <section className="border-y border-line bg-surface">
        <div className="mx-auto w-full max-w-6xl px-4 py-12 sm:px-6">
          <h2 className="text-xl font-semibold tracking-tight text-ink">How a review works</h2>
          <p className="mt-1 max-w-2xl text-sm text-muted">
            Every stage shows its real state. The interface never displays a fake progress bar or
            invented percentage.
          </p>
          <ol className="mt-7 grid gap-x-6 gap-y-7 sm:grid-cols-2 lg:grid-cols-3">
            {workflow.map((step, index) => {
              const Icon = step.icon
              return (
                <li key={step.title} className="flex gap-3">
                  <span className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-full border border-line bg-base font-mono text-xs font-semibold text-accent">
                    {String(index + 1).padStart(2, '0')}
                  </span>
                  <div>
                    <p className="flex items-center gap-2 text-sm font-semibold text-ink">
                      <Icon className="h-3.5 w-3.5 text-muted" aria-hidden="true" />
                      {step.title}
                    </p>
                    <p className="mt-1 text-xs leading-relaxed text-muted">{step.body}</p>
                  </div>
                </li>
              )
            })}
          </ol>
        </div>
      </section>

      <section className="mx-auto w-full max-w-6xl px-4 py-12 sm:px-6">
        <div className="surface-panel grid gap-6 p-6 lg:grid-cols-[1fr_1.2fr] lg:p-8">
          <div>
            <p className="text-[10px] font-semibold uppercase tracking-[0.18em] text-accent">
              Honest by design
            </p>
            <h2 className="mt-2 text-xl font-semibold tracking-tight text-ink">
              Evidence is hostile input. Findings are human decisions.
            </h2>
            <p className="mt-2 text-sm leading-relaxed text-muted">
              Memory images and every extracted string are treated as untrusted. Reports default to
              reviewed findings only, and provenance is stored beside each result.
            </p>
          </div>
          <ul className="grid gap-3 sm:grid-cols-2">
            <HonestyPoint title="No auto-confirmed findings" body="AI proposals stay pending until an investigator reviews them." />
            <HonestyPoint title="Traceable provenance" body="Finding → evidence → artifact → plugin output → timeline event." />
            <HonestyPoint title="No fabricated metrics" body="Unavailable counters are named, not filled with zeros." />
            <HonestyPoint title="Append-only history" body="Case changes and custody actions are recorded, never rewritten." />
          </ul>
        </div>
      </section>
    </div>
  )
}

function HonestyPoint({ title, body }: { title: string; body: string }) {
  return (
    <li className="rounded border border-line bg-base p-3">
      <p className="flex items-center gap-1.5 text-xs font-semibold text-ink">
        <CheckCircle2 className="h-3.5 w-3.5 text-status-success" aria-hidden="true" />
        {title}
      </p>
      <p className="mt-1 text-[11px] leading-relaxed text-muted">{body}</p>
    </li>
  )
}
