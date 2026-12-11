import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { LogoMark, Wordmark } from '@/components/Logo'
import { BOARD_ORDER, ringPath } from '@/lib/dartboard'

/** Dekorative Dartscheibe für die Markenfläche (nur ab lg sichtbar). */
function BrandBoard() {
  return (
    <svg viewBox="-160 -160 320 320" className="w-full max-w-sm opacity-60" aria-hidden="true">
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
      <aside className="relative hidden flex-col justify-between overflow-hidden bg-surface p-10 lg:flex xl:p-14">
        <div aria-hidden="true" className="absolute inset-0 bg-[url('/hero.jpg')] bg-cover bg-center opacity-50" />
        <div aria-hidden="true" className="absolute inset-0 bg-gradient-to-t from-background via-background/60 to-background/30" />
        <Link to="/" className="relative flex items-center gap-3">
          <LogoMark className="size-11" />
          <Wordmark className="text-3xl" />
        </Link>
        <div className="relative flex flex-1 items-center justify-center py-10">
          <BrandBoard />
        </div>
        <p className="heading relative max-w-md text-5xl leading-[0.95] xl:text-6xl">
          Jeder Wurf <span className="text-primary">zählt.</span>
        </p>
      </aside>

      <main className="flex flex-col justify-center px-5 py-10 sm:px-10">
        <div className="mx-auto flex w-full max-w-sm flex-col gap-8">
          <Link to="/" className="flex items-center gap-3 lg:hidden">
            <LogoMark className="size-10" />
            <Wordmark />
          </Link>
          <div>
            <h1 className="heading text-4xl">{title}</h1>
            {subtitle && <p className="mt-2 text-muted-foreground">{subtitle}</p>}
          </div>
          {children}
        </div>
      </main>
    </div>
  )
}
