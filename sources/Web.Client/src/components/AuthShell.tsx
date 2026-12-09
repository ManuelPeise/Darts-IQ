import type { ReactNode } from 'react'
import { LogoMark } from '@/components/Logo'
import { BOARD_ORDER, ringPath } from '@/lib/dartboard'

/** Dekorative Dartscheibe für die Markenfläche (nur ab lg sichtbar). */
function BrandBoard() {
  return (
    <svg viewBox="-160 -160 320 320" className="w-full max-w-md opacity-90" aria-hidden="true">
      {BOARD_ORDER.map((n, i) => {
        const even = i % 2 === 0
        const ring = even ? 'var(--primary)' : 'var(--success)'
        const single = even ? 'var(--surface-2)' : 'var(--surface-3)'
        return (
          <g key={n} stroke="var(--background)" strokeWidth="1">
            <path d={ringPath(i, 140, 152)} fill={ring} />
            <path d={ringPath(i, 98, 140)} fill={single} />
            <path d={ringPath(i, 86, 98)} fill={ring} />
            <path d={ringPath(i, 16, 86)} fill={single} />
          </g>
        )
      })}
      <circle r="16" fill="var(--success)" />
      <circle r="7" fill="var(--primary)" />
    </svg>
  )
}

/** Rahmen für Login/Registrierung: mobil eine Spalte, ab lg Markenfläche links und Formular rechts. */
export function AuthShell({ title, subtitle, children }: { title: string; subtitle?: string; children?: ReactNode }) {
  return (
    <div className="grid min-h-full lg:grid-cols-2">
      <aside className="hidden flex-col justify-between bg-surface p-10 lg:flex xl:p-14">
        <div className="flex items-center gap-3">
          <LogoMark className="size-10" />
          <span className="font-display text-2xl font-bold tracking-tight">Darts-IQ</span>
        </div>
        <div className="flex flex-1 items-center justify-center py-10">
          <BrandBoard />
        </div>
        <p className="max-w-md font-display text-3xl leading-tight font-bold tracking-tight xl:text-4xl">
          Jeder Dart zählt. <span className="text-muted-foreground">Erfassen, auswerten, besser werden.</span>
        </p>
      </aside>

      <main className="flex flex-col justify-center px-5 py-10 sm:px-10">
        <div className="mx-auto flex w-full max-w-sm flex-col gap-8">
          <div className="flex items-center gap-3 lg:hidden">
            <LogoMark className="size-10" />
            <span className="font-display text-2xl font-bold tracking-tight">Darts-IQ</span>
          </div>
          <div>
            <h1 className="font-display text-3xl font-bold tracking-tight">{title}</h1>
            {subtitle && <p className="mt-2 text-muted-foreground">{subtitle}</p>}
          </div>
          {children}
        </div>
      </main>
    </div>
  )
}
