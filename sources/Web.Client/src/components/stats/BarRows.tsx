import { cn } from '@/lib/utils'

export interface BarRow {
  label: string
  /** Balkenlänge, 0–100. */
  percent: number
  value: string
  hint?: string
}

/** Zeilen mit Beschriftung, Balken und Wert. */
export function BarRows({ rows, color = 'bg-success', labelWidth = 'w-14' }: { rows: BarRow[]; color?: string; labelWidth?: string }) {
  return (
    <ul className="flex flex-col gap-2">
      {rows.map((r) => (
        <li key={r.label} className="flex items-center gap-3">
          <span className={cn('shrink-0 font-display font-bold tabular', labelWidth)}>{r.label}</span>
          <div className="h-3 flex-1 overflow-hidden rounded-full bg-surface-3" aria-hidden="true">
            <div className={cn('h-full rounded-full', color)} style={{ width: `${Math.min(100, r.percent)}%` }} />
          </div>
          <span className="w-18 shrink-0 text-right tabular">
            <span className="font-semibold">{r.value}</span>
            {r.hint && <span className="block text-xs text-subtle-foreground">{r.hint}</span>}
          </span>
        </li>
      ))}
    </ul>
  )
}
