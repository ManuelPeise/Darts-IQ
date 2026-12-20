import { cn } from '@/lib/utils'

interface SegmentedProps<T extends string | number> {
  value: T
  options: { value: T; label: string }[]
  onChange: (value: T) => void
  label: string
  className?: string
  activeClassName?: string
}

/** Umschalter im Stil von Richtung A (z. B. Single/Double/Triple, 301/501/701). */
export function Segmented<T extends string | number>({
  value,
  options,
  onChange,
  label,
  className,
  activeClassName = 'bg-surface-3 text-foreground',
}: SegmentedProps<T>) {
  return (
    <div
      role="radiogroup"
      aria-label={label}
      className={cn('grid gap-1.5 rounded-lg bg-surface p-1', className)}
      style={{ gridTemplateColumns: `repeat(${options.length}, minmax(0, 1fr))` }}
    >
      {options.map((o) => (
        <button
          key={o.value}
          type="button"
          role="radio"
          aria-checked={o.value === value}
          onClick={() => onChange(o.value)}
          className={cn(
            'h-11 rounded-md text-[15px] leading-tight font-semibold text-muted-foreground transition-colors',
            o.value === value && activeClassName,
          )}
        >
          {o.label}
        </button>
      ))}
    </div>
  )
}
