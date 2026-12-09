import type { DartDto } from '@/api/types'
import { cn } from '@/lib/utils'

/** Die drei Darts der laufenden Aufnahme; leere Plätze gestrichelt. */
export function DartSlots({ darts }: { darts: DartDto[] }) {
  return (
    <div className="grid grid-cols-3 gap-2" aria-label="Aktuelle Aufnahme">
      {[0, 1, 2].map((i) => {
        const dart = darts[i]
        return (
          <div
            key={i}
            className={cn(
              'flex h-13 items-center justify-center rounded-lg font-display text-[22px] font-bold',
              dart ? 'bg-surface-3' : 'border-2 border-dashed border-border-strong text-sm font-normal text-subtle-foreground',
            )}
          >
            {dart ? dart.label : `Dart ${i + 1}`}
          </div>
        )
      })}
    </div>
  )
}
