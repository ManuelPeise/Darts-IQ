import { useState, type ReactNode } from 'react'
import { useNavigate } from 'react-router'
import { useMutation } from '@tanstack/react-query'
import { Bot, Plus, UserRound, Users, X } from 'lucide-react'
import { errorMessage } from '@/api/client'
import { gameApi } from '@/api/game'
import type { CreateGameRequest, CreateParticipantRequest, GameMode, X01OutMode } from '@/api/types'
import { useAuth } from '@/auth/AuthContext'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Segmented } from '@/components/ui/segmented'
import { Select } from '@/components/ui/select'
import { cn } from '@/lib/utils'
import { AREAS } from './areas'
import { MODE_INFO, isTrainingMode, segmentLabel } from './modes'

const MAX_PARTICIPANTS = 8

type Entry =
  | { key: number; type: 'Me' }
  | { key: number; type: 'User'; username: string }
  | { key: number; type: 'Guest'; guestName: string }
  | { key: number; type: 'Bot'; botLevel: number }

/** Omit über jede Variante der Union einzeln (Omit<Union> würde die Varianten zusammenfassen). */
type NewEntry = Entry extends infer E ? (E extends Entry ? Omit<E, 'key'> : never) : never

let nextKey = 1

function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-2">
      <Label>{label}</Label>
      {children}
    </div>
  )
}

/** Neues Spiel für einen Bereich: Lokal (X01, Cricket) oder Training (Trainingsmodi, standardmäßig allein). */
export function NewGameForm({ area }: { area: 'Local' | 'Training' }) {
  const { user } = useAuth()
  const navigate = useNavigate()
  const modes = AREAS[area].modes

  const [mode, setMode] = useState<GameMode>(modes[0])
  const [startScore, setStartScore] = useState(501)
  const [outMode, setOutMode] = useState<X01OutMode>('Double')
  const [legsToWin, setLegsToWin] = useState(3)
  const [targetSegment, setTargetSegment] = useState(16)
  const [targetMultiplier, setTargetMultiplier] = useState(2)
  const [dartCount, setDartCount] = useState(30)
  const [entries, setEntries] = useState<Entry[]>(() =>
    area === 'Local' ? [{ key: 0, type: 'Me' }, { key: nextKey++, type: 'Bot', botLevel: 3 }] : [{ key: 0, type: 'Me' }],
  )
  const [starter, setStarter] = useState(0)

  const add = (entry: NewEntry) => setEntries((e) => [...e, { ...entry, key: nextKey++ } as Entry])
  const update = (key: number, patch: Partial<Entry>) =>
    setEntries((e) => e.map((x) => (x.key === key ? ({ ...x, ...patch } as Entry) : x)))
  const remove = (key: number) => {
    setEntries((e) => e.filter((x) => x.key !== key))
    setStarter(0)
  }

  const create = useMutation({
    mutationFn: () => {
      const participants: CreateParticipantRequest[] = entries.map((e) => {
        switch (e.type) {
          case 'Me':
            return { type: 'User', username: user!.username }
          case 'User':
            return { type: 'User', username: e.username.trim() }
          case 'Guest':
            return { type: 'Guest', guestName: e.guestName.trim() || 'Gast' }
          case 'Bot':
            return { type: 'Bot', botLevel: e.botLevel }
        }
      })
      const request: CreateGameRequest = { mode, kind: area, participants, startingParticipantIndex: starter }
      if (mode === 'X01') request.x01 = { startScore, outMode, legsToWin }
      if (mode === 'Cricket') request.cricket = { legsToWin }
      if (mode === 'SegmentTraining') request.segmentTraining = { targetSegment, targetMultiplier: targetSegment === 25 ? Math.min(targetMultiplier, 2) : targetMultiplier, dartCount }
      return gameApi.create(request)
    },
    onSuccess: (state) => navigate(`/game/${state.gameId}`),
  })

  const entryName = (e: Entry, i: number) =>
    e.type === 'Me' ? user!.username : e.type === 'Bot' ? `Bot · Stufe ${e.botLevel}` : e.type === 'User' ? e.username || `Spieler ${i + 1}` : e.guestName || 'Gast'
  const invalidUser = entries.some((e) => e.type === 'User' && e.username.trim().length < 3)
  const legOptions = [3, 5, 7, 13].map((v) => ({ value: v, label: String(v) }))

  return (
    <Card className="flex flex-col gap-6">
      <div className={cn('grid grid-cols-2 gap-2', modes.length === 3 ? 'sm:grid-cols-3' : 'sm:grid-cols-2 xl:grid-cols-4')} role="radiogroup" aria-label="Spielmodus">
        {modes.map((m) => (
          <button
            key={m}
            type="button"
            role="radio"
            aria-checked={mode === m}
            onClick={() => setMode(m)}
            className={cn(
              'flex min-h-20 flex-col items-start gap-1 rounded-lg border-2 bg-surface-2 p-3 text-left transition-colors',
              mode === m ? 'border-primary' : 'border-transparent hover:border-border-strong',
            )}
          >
            <span className="font-display text-base font-bold">{MODE_INFO[m].label}</span>
            <span className="text-xs leading-snug text-muted-foreground">{MODE_INFO[m].description}</span>
          </button>
        ))}
      </div>

      <div className="grid gap-6 md:grid-cols-2 md:gap-8">
      <div className="flex flex-col gap-6">
      {mode === 'X01' && (
        <>
          {area === 'Training' && (
            <p className="text-sm text-muted-foreground">Allein üben – Averages und Checkouts zählen in deine Statistik (Bereich Training).</p>
          )}
          <Field label="Startpunkte">
            <Segmented label="Startpunkte" value={startScore} onChange={setStartScore} className="bg-surface-2"
              options={[301, 501, 701].map((v) => ({ value: v, label: String(v) }))} />
          </Field>
          <Field label="Check-out">
            <Segmented label="Check-out" value={outMode} onChange={setOutMode} className="bg-surface-2"
              options={[{ value: 'Double', label: 'Double Out' }, { value: 'Straight', label: 'Straight Out' }]} />
          </Field>
        </>
      )}
      {(mode === 'X01' || mode === 'Cricket') && (
        <Field label="First to … Legs">
          <Segmented label="Legs zum Sieg" value={legsToWin} onChange={setLegsToWin} className="bg-surface-2" options={legOptions} />
        </Field>
      )}
      {mode === 'SegmentTraining' && (
        <div className="grid grid-cols-2 gap-3">
          <Field label="Zielfeld">
            <Select aria-label="Zielfeld" value={targetSegment} onChange={(e) => setTargetSegment(Number(e.target.value))}>
              {[...Array.from({ length: 20 }, (_, i) => i + 1), 25].map((n) => (
                <option key={n} value={n}>{n === 25 ? 'Bull' : n}</option>
              ))}
            </Select>
          </Field>
          <Field label="Ring">
            <Select aria-label="Ring" value={targetSegment === 25 ? Math.min(targetMultiplier, 2) : targetMultiplier} onChange={(e) => setTargetMultiplier(Number(e.target.value))}>
              {(targetSegment === 25 ? [1, 2] : [1, 2, 3]).map((m) => (
                <option key={m} value={m}>
                  {targetSegment === 25 ? (m === 2 ? 'Bullseye' : 'Single Bull (25)') : m === 3 ? 'Triple' : m === 2 ? 'Double' : 'Single'}
                </option>
              ))}
            </Select>
          </Field>
          <div className="col-span-2">
            <Field label={`Darts: ${dartCount} auf ${segmentLabel(targetSegment, targetSegment === 25 ? Math.min(targetMultiplier, 2) : targetMultiplier)}`}>
              <Segmented label="Anzahl Darts" value={dartCount} onChange={setDartCount} className="bg-surface-2"
                options={[15, 30, 60, 99].map((v) => ({ value: v, label: String(v) }))} />
            </Field>
          </div>
        </div>
      )}

      {isTrainingMode(mode) && mode !== 'SegmentTraining' && (
        <p className="text-sm text-muted-foreground">Dieser Modus hat keine weiteren Einstellungen – ein Durchgang pro Spieler.</p>
      )}
      </div>

      <div className="flex flex-col gap-6">
      <Field label={area === 'Training' ? `Teilnehmer (${entries.length}/${MAX_PARTICIPANTS}) – allein oder mit Gästen` : `Spieler (${entries.length}/${MAX_PARTICIPANTS}) – in Wurfreihenfolge`}>
        <ul className="flex flex-col gap-2">
          {entries.map((e, i) => (
            <li key={e.key} className="flex items-center gap-2 rounded-lg bg-surface-2 p-2 pl-3">
              <span className="w-5 text-center font-display font-bold text-subtle-foreground">{i + 1}</span>
              <div className="min-w-0 flex-1">
                {e.type === 'Me' && <p className="truncate font-semibold">{user!.username} <span className="font-normal text-muted-foreground">(du)</span></p>}
                {e.type === 'User' && (
                  <Input aria-label={`Benutzername Spieler ${i + 1}`} placeholder="Benutzername" maxLength={50} value={e.username}
                    onChange={(ev) => update(e.key, { username: ev.target.value })} className="h-10 bg-surface" />
                )}
                {e.type === 'Guest' && (
                  <Input aria-label={`Name Gast ${i + 1}`} placeholder="Name des Gastes" maxLength={50} value={e.guestName}
                    onChange={(ev) => update(e.key, { guestName: ev.target.value })} className="h-10 bg-surface" />
                )}
                {e.type === 'Bot' && (
                  <div className="flex items-center gap-3">
                    <span className="font-semibold">Bot</span>
                    <Segmented label={`Stärke Bot ${i + 1}`} value={e.botLevel} onChange={(v) => update(e.key, { botLevel: v })}
                      className="flex-1 bg-surface p-0.5" activeClassName="bg-primary text-primary-foreground"
                      options={[1, 2, 3, 4, 5].map((v) => ({ value: v, label: String(v) }))} />
                  </div>
                )}
              </div>
              {e.type !== 'Me' && (
                <Button variant="ghost" size="icon" aria-label={`${entryName(e, i)} entfernen`} onClick={() => remove(e.key)}>
                  <X />
                </Button>
              )}
            </li>
          ))}
        </ul>
        {entries.length < MAX_PARTICIPANTS && (
          <div className="grid grid-cols-3 gap-2">
            <Button variant="outline" onClick={() => add({ type: 'Bot', botLevel: 3 })}><Plus aria-hidden="true" /><Bot aria-hidden="true" /><span className="max-[400px]:sr-only">Bot</span></Button>
            <Button variant="outline" onClick={() => add({ type: 'Guest', guestName: '' })}><Plus aria-hidden="true" /><UserRound aria-hidden="true" /><span className="max-[400px]:sr-only">Gast</span></Button>
            <Button variant="outline" onClick={() => add({ type: 'User', username: '' })}><Plus aria-hidden="true" /><Users aria-hidden="true" /><span className="max-[400px]:sr-only">Mitglied</span></Button>
          </div>
        )}
      </Field>

      {entries.length > 1 && (
        <Field label="Wer beginnt?">
          <Select aria-label="Wer beginnt" value={starter} onChange={(e) => setStarter(Number(e.target.value))}>
            {entries.map((e, i) => <option key={e.key} value={i}>{entryName(e, i)}</option>)}
          </Select>
        </Field>
      )}

      </div>
      </div>

      {create.error && <p role="alert" className="text-sm text-destructive">{errorMessage(create.error)}</p>}
      <Button size="lg" className="md:self-end md:px-10" onClick={() => create.mutate()} disabled={create.isPending || invalidUser}>
        {create.isPending ? 'Startet …' : `${MODE_INFO[mode].label} starten`}
      </Button>
    </Card>
  )
}
