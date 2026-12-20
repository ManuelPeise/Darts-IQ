import { TrendingDown, TrendingUp } from 'lucide-react'
import type { X01OverviewDto, X01SummaryDto } from '@/api/types'
import { cn } from '@/lib/utils'
import { AREAS, summaryOf, type Area } from './areas'
import { fmt1, fmtInt, fmtPct } from './format'

/** Form: letzte 10 Legs gegen den Schnitt des Zeitraums. Unter 0,5 Punkten ist es kein Trend. */
function Form({ s }: { s: X01SummaryDto }) {
  if (s.recentAverage === undefined) return null
  const diff = s.recentAverage - s.threeDartAverage
  const up = diff > 0
  const Icon = up ? TrendingUp : TrendingDown
  return (
    <span className="flex flex-wrap items-center gap-x-1.5 text-xs text-muted-foreground">
      <span>Letzte 10 Legs</span>
      <span className={cn('flex items-center gap-1 font-semibold tabular', Math.abs(diff) < 0.5 ? 'text-foreground' : up ? 'text-success' : 'text-warning')}>
        {Math.abs(diff) >= 0.5 && <Icon className="size-3.5" aria-hidden="true" />}
        {fmt1(s.recentAverage)}
      </span>
    </span>
  )
}

function Value({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <span className="flex flex-col gap-0.5">
      <span className="text-xs text-muted-foreground">{label}</span>
      <span className="font-display text-lg leading-tight font-bold tabular @2xl:text-2xl">{value}</span>
      {hint && <span className="hidden text-xs text-subtle-foreground tabular @2xl:block">{hint}</span>}
    </span>
  )
}

/** Gesamt, Training und Match nebeneinander. Die Auswahl bestimmt, was die Abschnitte darunter zeigen. */
export function AreaComparison({ overview, area, onChange }: { overview: X01OverviewDto; area: Area; onChange: (area: Area) => void }) {
  return (
    <div role="radiogroup" aria-label="Bereich" className="grid grid-cols-3 gap-2 @2xl:gap-4">
      {AREAS.map((a) => {
        const s = summaryOf(overview, a.value)
        const selected = a.value === area
        const empty = s.legsPlayed === 0
        return (
          <button
            key={a.value}
            type="button"
            role="radio"
            aria-checked={selected}
            onClick={() => onChange(a.value)}
            className={cn(
              'flex flex-col gap-3 rounded-xl border bg-surface p-3 text-left transition-colors @2xl:gap-4 @2xl:p-5',
              selected ? 'border-primary bg-surface-2' : 'border-border hover:border-border-strong',
            )}
          >
            <span className={cn('heading text-base @2xl:text-xl', selected ? 'text-primary' : 'text-foreground')}>{a.label}</span>
            <span className="flex flex-col gap-1">
              <span className="text-xs text-muted-foreground">3-Dart-Ø</span>
              <span className="font-display text-3xl leading-none font-bold tabular @2xl:text-5xl">{empty ? '–' : fmt1(s.threeDartAverage)}</span>
            </span>
            <span className="flex flex-col gap-2.5 @2xl:grid @2xl:grid-cols-2 @2xl:gap-4">
              <Value label="First 9 Ø" value={empty ? '–' : fmt1(s.first9Average)} hint={`${fmtInt(s.legsPlayed)} Legs`} />
              <Value label="Checkout" value={s.checkoutAttempts === 0 ? '–' : fmtPct(s.checkoutRate)} hint={`${fmtInt(s.checkoutHits)} von ${fmtInt(s.checkoutAttempts)} Darts`} />
            </span>
            <span className="text-xs text-subtle-foreground tabular @2xl:hidden">{fmtInt(s.legsPlayed)} Legs</span>
            <Form s={s} />
          </button>
        )
      })}
    </div>
  )
}
