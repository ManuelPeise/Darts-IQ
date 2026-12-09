import type { DoubleStatDto } from '@/api/types'
import { fmtPct } from './format'

/** Checkout-Quote je Double, nach Versuchen sortiert – die meistgespielten Doppel zuerst. */
export function DoublesList({ doubles }: { doubles: DoubleStatDto[] }) {
  if (doubles.length === 0) {
    return <p className="py-6 text-center text-muted-foreground">Noch keine Checkout-Versuche auf Doppel.</p>
  }
  const rows = [...doubles].sort((a, b) => b.attempts - a.attempts).slice(0, 12)

  return (
    <ul className="flex flex-col gap-2">
      {rows.map((d) => (
        <li key={d.double} className="grid grid-cols-[3.25rem_1fr_4.5rem] items-center gap-3">
          <span className="font-display text-lg font-bold">{d.double}</span>
          <div className="h-3 overflow-hidden rounded-full bg-surface-3" aria-hidden="true">
            <div className="h-full rounded-full bg-success" style={{ width: `${Math.min(100, d.hitRate)}%` }} />
          </div>
          <span className="text-right tabular">
            <span className="font-semibold">{fmtPct(d.hitRate)}</span>
            <span className="block text-xs text-subtle-foreground">{d.hits}/{d.attempts}</span>
          </span>
        </li>
      ))}
    </ul>
  )
}
