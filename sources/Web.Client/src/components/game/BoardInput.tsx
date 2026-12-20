import { Redo2, Undo2 } from 'lucide-react'
import { BOARD_ORDER, labelPosition, ringPath } from '@/lib/dartboard'
import { cn } from '@/lib/utils'
import { segmentLabel } from './modes'

// Für die Eingabe sind Double- und Triple-Ring breiter als auf der echten Scheibe – sonst trifft der Daumen nicht.
const R = { bullseye: 15, outerBull: 34, tripleInner: 92, tripleOuter: 120, doubleInner: 146, doubleOuter: 174, numbers: 186 }

interface BoardInputProps {
  onDart: (segment: number, multiplier: 1 | 2 | 3) => void
  /** Ohne onUndo/onRedo entfallen die beiden Tasten (Korrektur einer Kamera-Aufnahme). */
  onUndo?: () => void
  onRedo?: () => void
  canUndo?: boolean
  canRedo?: boolean
  disabled: boolean
  /** Hervorgehobenes Zielfeld (Training), z. B. { segment: 16, multiplier: 2 } */
  target?: { segment: number; multiplier: number }
}

/** Dartscheibe zum Antippen. Farben wie auf dem Board, Ziel im Training mit Ring markiert. */
export function BoardInput({ onDart, onUndo, onRedo, canUndo, canRedo, disabled, target }: BoardInputProps) {
  const field = (segment: number, multiplier: 1 | 2 | 3, d: string, fill: string, key: string) => {
    const isTarget = target && target.segment === segment && target.multiplier === multiplier
    return (
      <path
        key={key}
        d={d}
        fill={fill}
        stroke={isTarget ? 'var(--warning)' : 'var(--background)'}
        strokeWidth={isTarget ? 3 : 1}
        role="button"
        tabIndex={-1}
        aria-label={segmentLabel(segment, multiplier)}
        // Kein Fokusrahmen beim Antippen (Touch-Browser setzen sonst einen hellen Rahmen um das Feld).
        className="cursor-pointer outline-none transition-[filter] hover:brightness-125 focus:outline-none active:brightness-150"
        onPointerDown={(e) => e.preventDefault()}
        onClick={() => !disabled && onDart(segment, multiplier)}
      />
    )
  }

  const key = 'flex h-12 items-center justify-center rounded-lg bg-surface-2 font-semibold transition-transform active:scale-95 disabled:opacity-40 [&_svg]:size-5'

  return (
    <div className="flex min-h-0 flex-1 flex-col gap-2.5">
      <div className={cn('flex min-h-0 flex-1 items-center justify-center', disabled && 'pointer-events-none opacity-60')}>
        <svg viewBox="-196 -196 392 392" className="aspect-square h-full max-h-[min(100%,26rem)] w-auto max-w-full" aria-label="Dartscheibe – Feld antippen">
          <circle r="196" fill="var(--surface)" />
          {BOARD_ORDER.map((n, i) => {
            const even = i % 2 === 0
            const single = even ? '#1A1D1A' : '#E9E4D6'
            const ring = even ? '#D9363E' : '#1F9D55'
            const pos = labelPosition(i, R.numbers)
            return (
              <g key={n}>
                {field(n, 2, ringPath(i, R.doubleInner, R.doubleOuter), ring, `${n}d`)}
                {field(n, 1, ringPath(i, R.tripleOuter, R.doubleInner), single, `${n}so`)}
                {field(n, 3, ringPath(i, R.tripleInner, R.tripleOuter), ring, `${n}t`)}
                {field(n, 1, ringPath(i, R.outerBull, R.tripleInner), single, `${n}si`)}
                <text x={pos.x} y={pos.y} fill="var(--muted-foreground)" fontSize="15" fontWeight="700" textAnchor="middle"
                  dominantBaseline="middle" fontFamily="var(--font-display)" pointerEvents="none">{n}</text>
              </g>
            )
          })}
          {field(25, 1, `M0 ${-R.outerBull} A${R.outerBull} ${R.outerBull} 0 1 1 0 ${R.outerBull} A${R.outerBull} ${R.outerBull} 0 1 1 0 ${-R.outerBull}Z`, '#1F9D55', 'ob')}
          {field(25, 2, `M0 ${-R.bullseye} A${R.bullseye} ${R.bullseye} 0 1 1 0 ${R.bullseye} A${R.bullseye} ${R.bullseye} 0 1 1 0 ${-R.bullseye}Z`, '#D9363E', 'be')}
        </svg>
      </div>
      <div className={cn('grid gap-1.5', onUndo && 'grid-cols-[2fr_1fr_1fr]')}>
        <button type="button" disabled={disabled} onClick={() => onDart(0, 1)} className={cn(key, 'text-muted-foreground')}>Miss</button>
        {onUndo && <button type="button" disabled={disabled || !canUndo} onClick={onUndo} aria-label="Rückgängig" className={cn(key, 'bg-surface-3')}><Undo2 aria-hidden="true" /></button>}
        {onRedo && <button type="button" disabled={disabled || !canRedo} onClick={onRedo} aria-label="Wiederherstellen" className={cn(key, 'bg-surface-3')}><Redo2 aria-hidden="true" /></button>}
      </div>
    </div>
  )
}
