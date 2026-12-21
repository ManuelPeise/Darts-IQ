import { useState } from 'react'
import { Check, Plus, Redo2, Trash2, Undo2 } from 'lucide-react'
import type { CurrentVisitDto, TurnDto, VisitDartDto, VisitDto } from '@/api/types'
import { DartMap, type MapDart } from '@/components/board/DartMap'
import { segmentLabel } from '@/components/game/modes'
import { Button } from '@/components/ui/button'
import { Segmented } from '@/components/ui/segmented'
import { fieldAt, fieldCenter, type BoardPoint } from '@/lib/dartboard'
import { alternatives, visibleDarts, type Field, type VisitEdit } from './visit'

interface VisitPanelProps {
  current: CurrentVisitDto | undefined
  /** Laufende Aufnahme der Kamera; ohne sie zeigt die Scheibe die Würfe des Bots oder ist leer. */
  visit: VisitDto | undefined
  /** Wem die Aufnahme gehört. */
  playerName: string | undefined
  /** Laufende Aufnahme des Bots (stecken nicht wirklich, stehen in der Feldmitte). */
  botTurn: TurnDto | undefined
  /** Wer gerade werfen soll. */
  waitingFor: string | undefined
  edit: VisitEdit
  onEdit: (edit: VisitEdit) => void
  busy: boolean
  onCorrect: (detectionId: number, field: Field, at?: BoardPoint) => void
  onRemove: (detectionId: number) => void
  onAdd: (field: Field, index: number | null, at?: BoardPoint) => void
  onClose: () => void
  /** „Alles stimmt“: alle Darts der Aufnahme geprüft. */
  onConfirm: () => void
  /** Dart von Hand eintragen, wenn die Kamera gar nichts erkannt hat. */
  onManual: ((field: Field) => void) | undefined
  onUndo: () => void
  onRedo: () => void
  canUndo: boolean
  canRedo: boolean
}

const label = ({ segment, multiplier }: Field) => (multiplier === 1 && segment !== 25 ? `S${segment}` : segmentLabel(segment, multiplier))
const isSure = (d: VisitDartDto) => !d.isEstimated && d.outcome !== 'Late'

const toMapDart = (d: VisitDartDto, reviewing: boolean): MapDart => ({
  id: d.detectionId,
  label: d.label,
  at: d.positionXMm != null && d.positionYMm != null ? { x: d.positionXMm, y: d.positionYMm } : fieldCenter(d.segment, d.multiplier),
  // Bei der Prüfung sind alle ungeprüften Darts gelb, auch die sicheren.
  sure: isSure(d) && !(reviewing && d.needsReview),
  faded: d.outcome === 'Extra' || d.outcome === 'Ignored',
})

/** Kamera-Spiel: Scheibe mit den erkannten Darts. Punkte verschieben korrigiert, solange die Darts stecken. */
export function VisitPanel(props: VisitPanelProps) {
  const { current, visit, playerName, botTurn, waitingFor, edit, onEdit, busy, onCorrect, onRemove, onAdd, onClose, onConfirm, onManual } = props
  const darts = visit ? visibleDarts(visit.darts) : []
  const awaiting = visit?.status === 'AwaitingDarts'
  const reviewing = visit?.status === 'AwaitingReview'
  const unreviewed = darts.filter((d) => d.needsReview).length
  const selected = edit?.kind === 'dart' && visit?.canCorrect ? darts.find((d) => d.detectionId === edit.detectionId) : undefined
  const adding = awaiting || edit?.kind === 'add'
  const win = darts.some((d) => d.outcome === 'WinPending')

  // Stelle eines nachgetragenen Darts; neue Darts setzen die Wahl zurück.
  const [choice, setChoice] = useState({ count: 0, position: 0 })
  const position = choice.count === darts.length ? choice.position : darts.length
  const add = (field: Field, at?: BoardPoint) =>
    visit ? onAdd(field, position < darts.length ? position : null, at) : onManual?.(field)

  const place = (at: BoardPoint) => {
    if (busy) return
    if (adding) add(fieldAt(at), at)
    else if (selected) onCorrect(selected.detectionId, fieldAt(at), at)
  }

  const mapDarts = darts.length > 0 ? darts.map((d) => toMapDart(d, reviewing))
    : (botTurn?.darts ?? []).map((d, i) => ({ id: -1 - i, label: d.label, at: fieldCenter(d.segment, d.multiplier), sure: true }))

  const headline = awaiting ? (visit.missingDarts === 1 ? 'Ein Dart fehlt' : `${visit.missingDarts} Darts fehlen`)
    : adding ? 'Dart nachtragen'
    : selected ? `${selected.label} ändern`
    : reviewing ? (playerName ? `${playerName}: Darts prüfen` : 'Darts prüfen')
    : win ? `Game shot, ${playerName}!`
    : visit && playerName ? (visit.missingDarts > 0 ? `${playerName} wirft` : `${playerName}: Darts ziehen`)
    : visit ? 'Darts warten, bis der Bot fertig ist'
    : waitingFor ? `${waitingFor} wirft` : ''
  const hint = awaiting ? `Wohin ging ${visit.missingDarts === 1 ? 'er' : 'der nächste'}? Tippe auf die Scheibe.`
    : adding ? 'Tippe auf die Scheibe.'
    : selected ? 'Punkt verschieben, auf die Scheibe tippen oder unten wählen.'
    : reviewing ? 'Stimmen die Felder? Sonst Dart antippen oder Punkt verschieben.'
    : darts.some((d) => !isSure(d)) ? 'Gelbe Punkte sind unsicher. Zum Korrigieren verschieben.'
    : darts.length > 0 && visit?.canCorrect ? (unreviewed > 0 ? 'Stimmt ein Dart nicht, verschiebe den Punkt. Nach dem Ziehen wird kurz geprüft.' : 'Stimmt ein Dart nicht, verschiebe den Punkt. Ziehen bestätigt.')
    : null

  return (
    <div className="flex min-h-0 flex-1 flex-col gap-2.5">
      <div className="min-h-11 text-center" aria-live="polite">
        <h2 className="font-semibold">{headline}</h2>
        {hint && <p className="text-sm text-muted-foreground">{hint}</p>}
        {current && current.waitingDarts > 0 && <p className="text-sm text-warning">Weitere Darts warten auf den Abschluss.</p>}
      </div>

      <div className="flex min-h-56 flex-1 items-center justify-center lg:min-h-0">
        <DartMap darts={mapDarts} selectedId={selected?.detectionId} editable={!!visit?.canCorrect && !busy && !adding} placing={!busy && (adding || !!selected)}
          onSelect={(id) => onEdit(selected?.detectionId === id ? null : { kind: 'dart', detectionId: id })}
          onMove={(id, at) => onCorrect(id, fieldAt(at), at)} onPlace={place} />
      </div>

      {adding && darts.length > 0 && (
        <div className="flex items-center gap-3">
          <span className="text-sm whitespace-nowrap text-muted-foreground">Geworfen als</span>
          <Segmented label="Stelle in der Aufnahme" value={position} onChange={(p) => setChoice({ count: darts.length, position: p })} className="flex-1"
            options={Array.from({ length: darts.length + 1 }, (_, i) => ({ value: i, label: `${i + 1}.` }))} />
        </div>
      )}

      <div className="flex min-h-11 flex-wrap items-center justify-center gap-2">
        {adding ? (
          <>
            <Button variant={awaiting ? 'primary' : 'outline'} disabled={busy} onClick={() => add({ segment: 0, multiplier: 1 })}>Daneben</Button>
            {!awaiting && <Button variant="ghost" disabled={busy} onClick={() => onEdit(null)}>Abbrechen</Button>}
          </>
        ) : selected ? (
          <>
            {(!isSure(selected) || selected.needsReview) && (
              <Button className="px-4" disabled={busy} onClick={() => onCorrect(selected.detectionId, selected)}><Check aria-hidden="true" />{selected.label} stimmt</Button>
            )}
            {alternatives(selected, reviewing ? 2 : 1).map((f) => (
              <Button key={label(f)} variant="secondary" className="px-3.5" disabled={busy} onClick={() => onCorrect(selected.detectionId, f)}>{label(f)}</Button>
            ))}
            <Button variant="ghost" className="px-3" disabled={busy} onClick={() => onRemove(selected.detectionId)}><Trash2 aria-hidden="true" />Kein Dart</Button>
            <Button variant="ghost" disabled={busy} onClick={() => onEdit(null)}>Abbrechen</Button>
          </>
        ) : reviewing ? (
          <>
            <Button variant="primary" className="px-5" disabled={busy} onClick={onConfirm}><Check aria-hidden="true" />Alles stimmt</Button>
            <Button variant="outline" disabled={busy} onClick={() => onEdit({ kind: 'add' })}><Plus aria-hidden="true" />Dart nachtragen</Button>
          </>
        ) : visit ? (
          <>
            {visit.canCorrect && unreviewed > 0 && <Button variant="outline" disabled={busy} onClick={onConfirm}><Check aria-hidden="true" />Alles stimmt</Button>}
            {visit.canCorrect && <Button variant="outline" disabled={busy} onClick={() => onEdit({ kind: 'add' })}><Plus aria-hidden="true" />Dart nachtragen</Button>}
            {visit.gameId != null && <Button variant="ghost" disabled={busy} onClick={onClose}>Aufnahme abschließen</Button>}
          </>
        ) : (
          <>
            {onManual && <Button variant="outline" disabled={busy} onClick={() => onEdit({ kind: 'add' })}><Plus aria-hidden="true" />Dart von Hand</Button>}
            <Button variant="ghost" size="icon" aria-label="Rückgängig" disabled={busy || !props.canUndo} onClick={props.onUndo}><Undo2 /></Button>
            <Button variant="ghost" size="icon" aria-label="Wiederherstellen" disabled={busy || !props.canRedo} onClick={props.onRedo}><Redo2 /></Button>
          </>
        )}
      </div>
    </div>
  )
}
