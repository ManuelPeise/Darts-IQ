import { cn } from '@/lib/utils'

interface SwitchRowProps {
  id: string
  label: string
  description?: string
  checked: boolean
  disabled?: boolean
  onChange: (checked: boolean) => void
}

/** Zeile mit Beschriftung und Schalter (role="switch"), ganze Zeile klickbar. */
export function SwitchRow({ id, label, description, checked, disabled, onChange }: SwitchRowProps) {
  return (
    <label htmlFor={id} className={cn('flex min-h-11 cursor-pointer items-center gap-3 py-1.5', disabled && 'cursor-not-allowed opacity-50')}>
      <span className="flex-1">
        <span className="block text-[15px] font-medium">{label}</span>
        {description && <span className="block text-sm text-muted-foreground">{description}</span>}
      </span>
      <button
        id={id}
        type="button"
        role="switch"
        aria-checked={checked}
        disabled={disabled}
        onClick={() => onChange(!checked)}
        className={cn('relative h-7 w-12 shrink-0 rounded-full transition-colors', checked ? 'bg-primary' : 'bg-surface-3')}
      >
        <span className={cn('absolute top-1 left-1 size-5 rounded-full bg-white transition-transform', checked && 'translate-x-5')} />
      </button>
    </label>
  )
}
