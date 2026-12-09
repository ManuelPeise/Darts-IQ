import { cn } from '@/lib/utils'

interface StatTileProps {
  label: string
  value: string
  hint?: string
  accent?: 'primary' | 'success'
  large?: boolean
}

export function StatTile({ label, value, hint, accent, large }: StatTileProps) {
  return (
    <div className="flex flex-col gap-1 rounded-lg bg-surface p-3.5">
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
