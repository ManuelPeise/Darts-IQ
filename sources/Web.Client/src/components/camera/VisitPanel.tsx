import { useState, type ReactNode } from 'react'
import { Check, Plus, Trash2 } from 'lucide-react'
import type { CurrentVisitDto, VisitDartDto, VisitDto } from '@/api/types'
import type { Multiplier } from '@/components/game/Keypad'
import { segmentLabel } from '@/components/game/modes'
import { Button } from '@/components/ui/button'
import { Segmented } from '@/components/ui/segmented'
import { alternatives, visibleDarts, type Field, type VisitEdit } from './visit'

interface VisitPanelProps {
  current: CurrentVisitDto
  visit: VisitDto
  /** Wem die Aufnahme gehört. */
  playerName: string | undefined
  edit: VisitEdit
  onEdit: (edit: VisitEdit) => void
  busy: boolean
  onCorrect: (detectionId: number, field: Field) => void
  onRemove: (detectionId: number) => void
  onAdd: (field: Field, index: number | null) => void
  onClose: () => void
  /** Tastatur oder Dartscheibe, je nach Einstellung. */
  renderInput: (onDart: (segment: number, multiplier: Multiplier) => void) => ReactNode
}

const label = ({ segment, multiplier }: Field) => (multiplier === 1 && segment !== 25 ? `S${segment}` : segmentLabel(segment, multiplier))

/** Ersetzt die Eingabe, solange eine Kamera-Aufnahme läuft: korrigieren, nachtragen, abschließen. */
export function VisitPanel(props: VisitPanelProps) {
  const { visit, edit, playerName, current } = props
  const selected = edit?.kind === 'dart' ? visit.darts.find((d) => d.detectionId === edit.detectionId) : undefined

  if (visit.status === 'AwaitingDarts') return <AddDart key={visit.darts.length} {...props} />
  if (selected && visit.canCorrect) return <CorrectDart key={selected.detectionId} dart={selected} {...props} />
  if (edit?.kind === 'add') return <AddDart key={visit.darts.length} {...props} />

  const win = visit.darts.some((d) => d.outcome === 'WinPending')
  const estimated = visibleDarts(visit.darts).some((d) => d.isEstimated)
  return (
    <div className="flex flex-1 flex-col items-center justify-center gap-5 text-center">
      <div className="flex max-w-md flex-col gap-2">
        <h2 className="heading text-2xl">{win ? `Game shot, ${playerName}!` : visit.missingDarts > 0 ? `${playerName} wirft` : `${playerName}: Darts ziehen`}</h2>
        <p className="text-muted-foreground">
          {win ? 'Darts ziehen bestätigt den Sieg. ' : 'Ziehen bestätigt die Aufnahme. '}
          {estimated ? 'Gelb markierte Darts sind geschätzt – zum Prüfen antippen.' : 'Stimmt ein Dart nicht, tippe ihn an.'}
        </p>
        {current.waitingDarts > 0 && <p className="text-sm text-warning">Weitere Darts warten auf den Abschluss.</p>}
      </div>
      <div className="flex flex-wrap justify-center gap-2">
        <Button variant="outline" disabled={props.busy} onClick={() => props.onEdit({ kind: 'add' })}><Plus aria-hidden="true" />Dart nachtragen</Button>
        <Button variant="ghost" disabled={props.busy} onClick={props.onClose}>Aufnahme abschließen</Button>
      </div>
    </div>
  )
}

function CorrectDart({ dart, busy, onCorrect, onRemove, onEdit, renderInput }: VisitPanelProps & { dart: VisitDartDto }) {
  return (
    <div className="flex min-h-0 flex-1 flex-col gap-2.5">
      <div className="flex items-center gap-2">
        <h2 className="flex-1 font-semibold">{dart.label} ändern</h2>
        <Button variant="ghost" className="px-3" disabled={busy} onClick={() => onRemove(dart.detectionId)}><Trash2 aria-hidden="true" />Kein Dart</Button>
        <Button variant="outline" disabled={busy} onClick={() => onEdit(null)}>Abbrechen</Button>
      </div>
      <div className="flex gap-1.5 sm:gap-2" role="group" aria-label="Vorschläge">
        {(dart.isEstimated || dart.outcome === 'Late') && (
          <Button className="px-4 max-sm:gap-1" disabled={busy} onClick={() => onCorrect(dart.detectionId, dart)}><Check aria-hidden="true" />{dart.label} stimmt</Button>
        )}
        {alternatives(dart).map((f) => (
          <Button key={label(f)} variant="secondary" className="min-w-0 px-3.5" disabled={busy} onClick={() => onCorrect(dart.detectionId, f)}>{label(f)}</Button>
        ))}
      </div>
      {renderInput((segment, multiplier) => onCorrect(dart.detectionId, { segment, multiplier }))}
    </div>
  )
}

function AddDart({ visit, playerName, busy, onAdd, onEdit, renderInput }: VisitPanelProps) {
  const count = visibleDarts(visit.darts).length
  const [position, setPosition] = useState(count)
  const awaiting = visit.status === 'AwaitingDarts'
  const add = (field: Field) => onAdd(field, position < count ? position : null)

  return (
    <div className="flex min-h-0 flex-1 flex-col gap-2.5">
      <div className="flex items-center gap-2">
        <div className="flex-1">
          <h2 className="font-semibold">{awaiting ? (visit.missingDarts === 1 ? 'Ein Dart fehlt' : `${visit.missingDarts} Darts fehlen`) : 'Dart nachtragen'}</h2>
          {awaiting && <p className="text-sm text-muted-foreground">Die Kamera hat nicht alle Darts von {playerName} erkannt. Wohin ging {visit.missingDarts === 1 ? 'er' : 'der nächste'}?</p>}
        </div>
        {awaiting
          ? <Button disabled={busy} onClick={() => add({ segment: 0, multiplier: 1 })}>Daneben</Button>
          : <Button variant="outline" disabled={busy} onClick={() => onEdit(null)}>Abbrechen</Button>}
      </div>
      {count > 0 && (
        <div className="flex items-center gap-3">
          <span className="text-sm whitespace-nowrap text-muted-foreground">Geworfen als</span>
          <Segmented label="Stelle in der Aufnahme" value={position} onChange={setPosition} className="flex-1"
            options={Array.from({ length: count + 1 }, (_, i) => ({ value: i, label: `${i + 1}.` }))} />
        </div>
      )}
      {renderInput((segment, multiplier) => add({ segment, multiplier }))}
    </div>
  )
}
