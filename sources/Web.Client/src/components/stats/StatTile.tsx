import { cn } from '@/lib/utils'

interface StatTileProps {
  label: string
  value: string
  hint?: string
  accent?: 'primary' | 'success'
  large?: boolean
  /** Innerhalb einer Karte: eine Stufe heller. */
  nested?: boolean
}

export function StatTile({ label, value, hint, accent, large, nested }: StatTileProps) {
  return (
    <div className={cn('flex flex-col gap-1 rounded-lg p-3.5', nested ? 'bg-surface-2' : 'bg-surface')}>
      <span className="text-xs tracking-[0.06em] text-muted-foreground uppercase">{label}</span>
      <span
        className={cn(
          'font-display leading-none font-bold tabular',
          large ? 'text-5xl' : 'text-3xl',
          accent === 'primary' && 'text-primary',
          accent === 'success' && 'text-success',
        )}
      >
        {value}
      </span>
      {hint && <span className="text-xs text-subtle-foreground">{hint}</span>}
    </div>
  )
}
