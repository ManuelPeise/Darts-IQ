import type { VisitDartDto, VisitDto } from '@/api/types'
import { cn } from '@/lib/utils'
import { visibleDarts, type VisitEdit } from './visit'

function hint(d: VisitDartDto, reviewing: boolean) {
  if (d.outcome === 'Late') return 'zu spät – übernehmen?'
  if (d.outcome === 'Extra' || d.outcome === 'Ignored') return 'zählt nicht'
  if (d.outcome === 'Held') return 'wartet'
  if (reviewing && d.needsReview) return d.isEstimated ? 'geschätzt – prüfen' : 'prüfen'
  if (d.isEstimated) return 'geschätzt'
  return null
}

/** Darts der Kamera-Aufnahme; antippen zum Korrigieren, solange sie stecken oder geprüft werden. */
export function VisitSlots({ visit, edit, onEdit, disabled }: { visit: VisitDto; edit: VisitEdit; onEdit: (e: VisitEdit) => void; disabled: boolean }) {
  const darts = visibleDarts(visit.darts)
  const empty = Math.max(0, 3 - darts.length)
  const reviewing = visit.status === 'AwaitingReview'

  return (
    <div className="grid grid-cols-3 gap-2" role="group" aria-label="Aufnahme der Kamera">
      {darts.map((d) => {
        const selected = edit?.kind === 'dart' && edit.detectionId === d.detectionId
        const text = hint(d, reviewing)
        const attention = d.isEstimated || d.outcome === 'Late' || (reviewing && d.needsReview)
        return (
          <button
            key={d.detectionId}
            type="button"
            disabled={disabled || !visit.canCorrect}
            aria-pressed={selected}
            aria-label={`${d.label}${text ? `, ${text}` : ''}${visit.canCorrect ? ' – korrigieren' : ''}`}
            onClick={() => onEdit(selected ? null : { kind: 'dart', detectionId: d.detectionId })}
            className={cn(
              'flex h-15 flex-col items-center justify-center rounded-lg border-2 bg-surface-3 font-display text-[22px] leading-tight font-bold transition-colors',
              selected ? 'border-primary' : attention ? 'border-warning' : 'border-transparent',
              (d.outcome === 'Extra' || d.outcome === 'Ignored') && 'opacity-50',
            )}
          >
            {d.label}
            {text && <span className={cn('font-sans text-xs font-medium', attention ? 'text-warning' : 'text-muted-foreground')}>{text}</span>}
          </button>
        )
      })}
      {Array.from({ length: empty }, (_, i) => (
        <div key={`empty-${i}`} className="flex h-15 items-center justify-center rounded-lg border-2 border-dashed border-border-strong text-sm text-subtle-foreground">
          Dart {darts.length + i + 1}
        </div>
      ))}
    </div>
  )
}
