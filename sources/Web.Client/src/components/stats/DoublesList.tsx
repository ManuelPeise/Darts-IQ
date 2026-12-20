import type { CheckoutDoubleDto } from '@/api/types'
import { cn } from '@/lib/utils'
import { fmtPct } from './format'

/** Quote je Doppel, die meistgespielten zuerst. Antippen zeigt das Doppel in der Lupe. */
export function DoublesList({ doubles, selected, onSelect }: { doubles: CheckoutDoubleDto[]; selected: string; onSelect: (label: string) => void }) {
  return (
    <div role="radiogroup" aria-label="Doppel" className="flex flex-col gap-1">
      {doubles.slice(0, 8).map((d) => {
        const active = d.label === selected
        return (
          <button key={d.label} type="button" role="radio" aria-checked={active} onClick={() => onSelect(d.label)}
            className={cn('flex min-h-11 items-center gap-3 rounded-md border px-3 py-1.5 text-left transition-colors', active ? 'border-primary bg-surface-2' : 'border-transparent hover:bg-surface-2')}>
            <span className={cn('w-12 shrink-0 font-display text-lg font-bold', active && 'text-primary')}>{d.label}</span>
            <span className="h-3 flex-1 overflow-hidden rounded-full bg-surface-3" aria-hidden="true">
              <span className="block h-full rounded-full bg-success" style={{ width: `${Math.min(100, d.hitRate)}%` }} />
            </span>
            <span className="w-16 shrink-0 text-right tabular">
              <span className="block leading-tight font-semibold">{fmtPct(d.hitRate)}</span>
              <span className="block text-xs text-subtle-foreground">{d.hits}/{d.attempts}</span>
            </span>
          </button>
        )
      })}
    </div>
  )
}
