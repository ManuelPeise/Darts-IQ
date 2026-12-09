import type { ReactNode } from 'react'
import { cn } from '@/lib/utils'

interface PlayerRowProps {
  name: string
  sub?: ReactNode
  value: ReactNode
  active: boolean
  winner?: boolean
  done?: boolean
}

/** Kompakte Spielerzeile für Spiele mit mehr als zwei Teilnehmern und Trainingsmodi. */
export function PlayerRow({ name, sub, value, active, winner, done }: PlayerRowProps) {
  return (
    <div
      aria-current={active ? 'true' : undefined}
      className={cn(
        'flex items-center gap-3 rounded-lg border-2 bg-surface px-3.5 py-2 transition-[border-color,opacity]',
        active ? 'border-primary' : 'border-transparent',
        !active && !winner && 'opacity-75',
        winner && 'border-success opacity-100',
      )}
    >
      <div className="min-w-0 flex-1">
        <p className="truncate font-semibold">{name}</p>
        {sub && <p className="truncate text-xs text-muted-foreground">{sub}</p>}
      </div>
      <div className={cn('font-display text-3xl leading-none font-bold tabular', done && 'text-success')}>{value}</div>
    </div>
  )
}
