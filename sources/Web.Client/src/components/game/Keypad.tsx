import { Undo2, Redo2 } from 'lucide-react'
import { Segmented } from '@/components/ui/segmented'
import { cn } from '@/lib/utils'

export type Multiplier = 1 | 2 | 3

interface KeypadProps {
  multiplier: Multiplier
  onMultiplierChange: (m: Multiplier) => void
  onDart: (segment: number, multiplier: Multiplier) => void
  /** Ohne onUndo/onRedo entfallen die beiden Tasten (Korrektur einer Kamera-Aufnahme). */
  onUndo?: () => void
  onRedo?: () => void
  canUndo?: boolean
  canRedo?: boolean
  disabled: boolean
}

const NUMBERS = Array.from({ length: 20 }, (_, i) => i + 1)

/** Zahlentastatur aus Richtung A: Multiplikator wählen, dann Segment tippen. */
export function Keypad({ multiplier, onMultiplierChange, onDart, onUndo, onRedo, canUndo, canRedo, disabled }: KeypadProps) {
  const key = 'rounded-lg bg-surface-2 font-display font-bold transition-[background-color,transform] active:scale-95 active:bg-surface-3 disabled:opacity-40'

  return (
    <div className="flex min-h-0 flex-1 flex-col gap-2.5">
      <Segmented<Multiplier>
        label="Multiplikator"
        value={multiplier}
        onChange={onMultiplierChange}
        activeClassName={multiplier === 1 ? 'bg-surface-3 text-foreground' : 'bg-primary text-primary-foreground'}
        options={[
          { value: 1, label: 'Single' },
          { value: 2, label: 'Double' },
          { value: 3, label: 'Triple' },
        ]}
      />
      <div className="grid min-h-0 flex-1 grid-cols-5 gap-1.5" style={{ gridAutoRows: 'minmax(44px, 1fr)' }}>
        {NUMBERS.map((n) => (
          <button key={n} type="button" disabled={disabled} onClick={() => onDart(n, multiplier)} className={cn(key, 'text-xl')}>
            {n}
          </button>
        ))}
        <button type="button" disabled={disabled} onClick={() => onDart(25, 1)} className={cn(key, 'text-[15px] text-success')}>
          25
        </button>
        <button type="button" disabled={disabled} onClick={() => onDart(25, 2)} className={cn(key, 'text-[15px] text-accent-red')}>
          Bull
        </button>
        <button type="button" disabled={disabled} onClick={() => onDart(0, 1)} className={cn(key, 'font-sans text-[15px] font-semibold text-muted-foreground')}>
          Miss
        </button>
        {onUndo && <button type="button" disabled={disabled || !canUndo} onClick={onUndo} aria-label="Rückgängig"
          className={cn(key, 'flex items-center justify-center bg-surface-3 [&_svg]:size-5')}>
          <Undo2 aria-hidden="true" />
        </button>}
        {onRedo && <button type="button" disabled={disabled || !canRedo} onClick={onRedo} aria-label="Wiederherstellen"
          className={cn(key, 'flex items-center justify-center bg-surface-3 [&_svg]:size-5')}>
          <Redo2 aria-hidden="true" />
        </button>}
      </div>
    </div>
  )
}
