import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Link, useNavigate } from 'react-router'
import { useMutation, useQuery } from '@tanstack/react-query'
import { Bot, Plus, UserRound, X } from 'lucide-react'
import { errorMessage } from '@/api/client'
import { DEFAULT_BOT_KEY, botApi, botKeys } from '@/api/bots'
import { gameApi } from '@/api/game'
import { leftBoardCamera, leftBoardKeys, startGameOnLeftBoard } from '@/api/leftBoard'
import type { BotDto, CreateGameRequest, CreateParticipantRequest, DetectionReview, DeviceSessionDto, GameInputMode, GameKind, GameMode, X01OutMode } from '@/api/types'
import { useAuth } from '@/auth/AuthContext'
import { useDevice } from '@/auth/useDevice'
import { PlayerSignIn } from '@/components/board/PlayerSignIn'
import { useCameraStatus } from '@/components/camera/useCamera'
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

/** Teilnehmer am eigenen Gerät: man selbst, Gäste und Bots (Mitspieler mit Konto kommen per Einladung). */
type Entry =
  | { key: number; type: 'Me' }
  | { key: number; type: 'Member'; userId: number; username: string; label: string }
  | { key: number; type: 'Guest'; guestName: string }
  | { key: number; type: 'Bot'; botKey: string }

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

const memberEntry = (p: DeviceSessionDto): Omit<Extract<Entry, { type: 'Member' }>, 'key'> => ({
  type: 'Member',
  userId: p.userId,
  username: p.username,
  label: p.displayName || p.username,
})

/**
 * Neues Spiel für einen Bereich: Spielen (Gegner: Gäste/Bots) oder Training (standardmäßig allein).
 * Mit `boardPlayers` (Board-Modus am Eingabegerät): die am Gerät verbundenen Spieler, Gäste und Bots.
 */
export function NewGameForm({ area, boardPlayers }: { area: GameKind; boardPlayers?: DeviceSessionDto[] }) {
  const board = boardPlayers !== undefined
  const { user } = useAuth()
  const { left } = useDevice()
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
    boardPlayers
      ? boardPlayers.slice(0, MAX_PARTICIPANTS).map((p) => ({ ...memberEntry(p), key: nextKey++ }))
      : area === 'Match'
        ? [{ key: 0, type: 'Me' }, { key: nextKey++, type: 'Bot', botKey: DEFAULT_BOT_KEY }]
        : [{ key: 0, type: 'Me' }],
  )
  const [starter, setStarter] = useState(0)
  // Vorgabe: Kamera, wenn sie gerade verbunden ist; eine eigene Wahl bleibt.
  // In der Web-App zählt die Kamera des Boards, das auf diesem Gerät eingerichtet (aber gerade verlassen) ist.
  const boardCamera = useCameraStatus(board)
  const leftCamera = useQuery({
    queryKey: leftBoardKeys.camera(left?.deviceId ?? 0),
    queryFn: () => leftBoardCamera(left!),
    enabled: !board && !!left,
    refetchInterval: 10_000,
  })
  const camera = board ? boardCamera : leftCamera.data
  const [chosenInput, setChosenInput] = useState<GameInputMode | null>(null)
  const inputMode: GameInputMode = !camera?.isPaired ? 'Manual' : chosenInput ?? (camera.isOnline ? 'Automatic' : 'Manual')
  // Prüfung nach dem Ziehen; Vorgabe: alle Darts (auch „sichere“ Darts liegen bei engen Gruppen gelegentlich daneben).
  const [detectionReview, setDetectionReview] = useState<DetectionReview>('All')

  // Board-Modus: Wer sich verbindet, spielt mit; wer sich abmeldet, fällt aus der Aufstellung.
  // Von Hand entfernte Spieler bleiben draußen, solange sie verbunden sind (bereits bekannt).
  const knownPlayers = useRef(new Set(boardPlayers?.map((p) => p.userId)))
  useEffect(() => {
    if (!boardPlayers) return
    const joined = boardPlayers.filter((p) => !knownPlayers.current.has(p.userId)).map((p) => ({ ...memberEntry(p), key: nextKey++ }))
    knownPlayers.current = new Set(boardPlayers.map((p) => p.userId))
    setEntries((e) => {
      const kept = e.filter((x) => x.type !== 'Member' || boardPlayers.some((p) => p.userId === x.userId))
      const added = joined.filter((j) => !kept.some((x) => x.type === 'Member' && x.userId === j.userId))
      return kept.length === e.length && added.length === 0 ? e : [...kept, ...added].slice(0, MAX_PARTICIPANTS)
    })
  }, [boardPlayers])
  useEffect(() => {
    if (starter >= entries.length) setStarter(0)
  }, [entries.length, starter])

  // Am Board hängt die Auswahl davon ab, wer verbunden ist (eigene Bots der Spieler).
  const playerIds = boardPlayers?.map((p) => p.userId).sort((a, b) => a - b).join(',')
  const bots = useQuery({ queryKey: [...botKeys.available, board ? `board:${playerIds}` : 'member'], queryFn: botApi.available, placeholderData: (old) => old })
  // Gewählter Bot nicht mehr verfügbar (Besitzer abgemeldet) → Standard-Bot.
  useEffect(() => {
    if (!bots.data || bots.isPlaceholderData) return
    const keys = new Set(bots.data.map((b) => b.key))
    setEntries((e) => e.some((x) => x.type === 'Bot' && !keys.has(x.botKey))
      ? e.map((x) => (x.type === 'Bot' && !keys.has(x.botKey) ? { ...x, botKey: DEFAULT_BOT_KEY } : x))
      : e)
  }, [bots.data, bots.isPlaceholderData])
  const botByKey = (key: string): BotDto | undefined => bots.data?.find((b) => b.key === key)

  // Ein Bot allein ergibt kein Spiel; ein Bot-Duell zum Zuschauen schon.
  const lonelyBot = entries.length === 1 && entries[0].type === 'Bot'
  const unaddedPlayers = (boardPlayers ?? []).filter((p) => !entries.some((e) => e.type === 'Member' && e.userId === p.userId))

  const add = (entry: NewEntry) => setEntries((e) => [...e, { ...entry, key: nextKey++ } as Entry])
  const update = (key: number, patch: Partial<Entry>) =>
    setEntries((e) => e.map((x) => (x.key === key ? ({ ...x, ...patch } as Entry) : x)))
  const remove = (key: number) => {
    setEntries((e) => e.filter((x) => x.key !== key))
    setStarter(0)
  }

  const create = useMutation({
    mutationFn: async () => {
      const participants: CreateParticipantRequest[] = entries.map((e) => {
        switch (e.type) {
          case 'Me':
            return { type: 'User', username: user!.username }
          case 'Member':
            return { type: 'User', username: e.username }
          case 'Guest':
            return { type: 'Guest', guestName: e.guestName.trim() || 'Gast' }
          case 'Bot':
            return botByKey(e.botKey)?.id ? { type: 'Bot', botId: botByKey(e.botKey)!.id! } : { type: 'Bot', botKey: e.botKey }
        }
      })
      const request: CreateGameRequest = { mode, kind: area, participants, startingParticipantIndex: starter, inputMode }
      if (inputMode === 'Automatic') request.detectionReview = detectionReview
      if (mode === 'X01') request.x01 = { startScore, outMode, legsToWin }
      if (mode === 'Cricket') request.cricket = { legsToWin }
      if (mode === 'SegmentTraining') request.segmentTraining = { targetSegment, targetMultiplier: targetSegment === 25 ? Math.min(targetMultiplier, 2) : targetMultiplier, dartCount }
      // Kamera-Spiel aus der Web-App: Das Board übernimmt, die Seite wird dabei neu geladen.
      if (!board && inputMode === 'Automatic') {
        await startGameOnLeftBoard(left!, request)
        return null
      }
      return gameApi.create(request)
    },
    onSuccess: (state) => state && navigate(`/game/${state.gameId}`),
  })

  const entryName = (e: Entry, i: number) =>
    e.type === 'Me' ? user!.username : e.type === 'Member' ? e.label : e.type === 'Bot' ? `Bot ${botByKey(e.botKey)?.name ?? e.botKey}` : e.guestName || `Gast ${i}`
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
      {camera?.isPaired && (
        <Field label="Darts zählen">
          <Segmented label="Darts zählen" value={inputMode} onChange={setChosenInput} className="bg-surface-2"
            options={[{ value: 'Automatic', label: 'Kamera' }, { value: 'Manual', label: 'Von Hand' }]} />
          <p className={cn('text-sm', inputMode === 'Automatic' && !camera.isOnline ? 'text-warning' : 'text-muted-foreground')}>
            {inputMode === 'Manual' ? (board ? 'Dieses Board sagt an, die Kamera zählt nicht mit.' : 'Du gibst die Darts auf diesem Gerät ein.')
              : camera.isOnline ? `Die Kamera-App zählt und sagt an.${board ? '' : ` Das Spiel läuft am Board „${left?.name}“ auf diesem Bildschirm.`}` : 'Die Kamera ist gerade nicht verbunden.'}
          </p>
        </Field>
      )}
      {camera?.isPaired && inputMode === 'Automatic' && (
        <Field label="Nach dem Ziehen prüfen">
          <Segmented label="Nach dem Ziehen prüfen" value={detectionReview} onChange={setDetectionReview} className="bg-surface-2"
            options={[{ value: 'All', label: 'Alle Darts' }, { value: 'Estimated', label: 'Unsichere' }, { value: 'Off', label: 'Aus' }]} />
          <p className="text-sm text-muted-foreground">
            {detectionReview === 'All' ? 'Nach dem Ziehen bestätigst du jede Aufnahme mit „Alles stimmt“ oder korrigierst sie.'
              : detectionReview === 'Estimated' ? 'Nach dem Ziehen fragt das Board nur nach Darts, bei denen die Kamera unsicher war.'
              : 'Ziehen bestätigt die Aufnahme. Korrigieren geht nur, solange die Darts stecken.'}
          </p>
        </Field>
      )}
      {/* Ohne Kamera-Auswahl sagen, warum – sonst sieht es aus, als gäbe es die Erkennung nicht. */}
      {board && camera && !camera.isPaired && (
        <p className="text-sm text-muted-foreground">
          Darts werden von Hand gezählt. Für die automatische Erkennung zuerst unter „Kamera“ das Handy koppeln.
        </p>
      )}
      {!board && !camera?.isPaired && !leftCamera.isLoading && (
        <p className="text-sm text-muted-foreground">
          {left ? 'Mit diesem Board ist gerade keine Kamera gekoppelt.' : 'Automatisch zählen mit der Kamera geht nur am Board.'}{' '}
          <Link to={left ? '/board' : '/board/setup'} className="font-semibold text-primary hover:underline">
            {left ? `Zum Board „${left.name}“` : 'Dieses Gerät als Board einrichten'}
          </Link>
        </p>
      )}
      <Field label={area === 'Training' ? `Teilnehmer (${entries.length}/${MAX_PARTICIPANTS}) – allein oder mit Gästen` : `Spieler (${entries.length}/${MAX_PARTICIPANTS}) – in Wurfreihenfolge`}>
        <ul className="flex flex-col gap-2">
          {entries.map((e, i) => (
            <li key={e.key} className="flex items-center gap-2 rounded-lg bg-surface-2 p-2 pl-3">
              <span className="w-5 text-center font-display font-bold text-subtle-foreground">{i + 1}</span>
              <div className="min-w-0 flex-1">
                {e.type === 'Me' && <p className="truncate font-semibold">{user!.username} <span className="font-normal text-muted-foreground">(du)</span></p>}
                {e.type === 'Member' && <p className="truncate font-semibold">{e.label}</p>}
                {e.type === 'Guest' && (
                  <Input aria-label={`Name Gast ${i + 1}`} placeholder="Name des Gastes" maxLength={50} value={e.guestName}
                    onChange={(ev) => update(e.key, { guestName: ev.target.value })} className="h-10 bg-surface" />
                )}
                {e.type === 'Bot' && (
                  <div className="flex flex-col gap-1">
                    <Select aria-label={`Bot ${i + 1}`} value={e.botKey} onChange={(ev) => update(e.key, { botKey: ev.target.value })} className="h-10 bg-surface">
                      {(['own', 'system'] as const).map((group) => {
                        const list = (bots.data ?? []).filter((b) => (b.id !== null) === (group === 'own'))
                        return list.length === 0 ? null : (
                          <optgroup key={group} label={group === 'system' ? 'System-Bots' : board ? 'Eigene Bots' : 'Meine Bots'}>
                            {list.map((b) => (
                              <option key={b.key} value={b.key}>{b.name} · {'●'.repeat(b.strengthLevel)}{'○'.repeat(5 - b.strengthLevel)}</option>
                            ))}
                          </optgroup>
                        )
                      })}
                      {!bots.data && <option value={e.botKey}>Bots laden …</option>}
                    </Select>
                    {botByKey(e.botKey) && <p className="line-clamp-2 text-xs text-muted-foreground">{botByKey(e.botKey)!.description}</p>}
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
        {board && entries.length < MAX_PARTICIPANTS && (
          <PlayerSignIn trigger={<><Plus aria-hidden="true" /><UserRound aria-hidden="true" />Spieler mit Konto</>} />
        )}
        {board && entries.length < MAX_PARTICIPANTS && (
          <div className="grid grid-cols-2 gap-2">
            <Button variant="outline" onClick={() => add({ type: 'Bot', botKey: DEFAULT_BOT_KEY })}><Plus aria-hidden="true" /><Bot aria-hidden="true" />Bot</Button>
            {unaddedPlayers.map((p) => (
              <Button key={p.userId} variant="outline" onClick={() => add(memberEntry(p))}>
                <Plus aria-hidden="true" />{p.displayName || p.username}
              </Button>
            ))}
            <Button variant="outline" onClick={() => add({ type: 'Guest', guestName: '' })}><Plus aria-hidden="true" /><UserRound aria-hidden="true" />Gast</Button>
          </div>
        )}
        {board && <p className="text-sm text-muted-foreground">
          {inputMode === 'Automatic' ? 'Die Kamera zählt alle Darts.' : 'Alle Darts werden hier am Board eingegeben.'} Mitspieler mit Konto melden sich hier an oder scannen den QR-Code – eine Einladung ist nicht nötig.
        </p>}
        {!board && entries.length < MAX_PARTICIPANTS && (
          <div className="grid grid-cols-2 gap-2">
            <Button variant="outline" onClick={() => add({ type: 'Bot', botKey: DEFAULT_BOT_KEY })}><Plus aria-hidden="true" /><Bot aria-hidden="true" />Bot</Button>
            <Button variant="outline" onClick={() => add({ type: 'Guest', guestName: '' })}><Plus aria-hidden="true" /><UserRound aria-hidden="true" />Gast</Button>
          </div>
        )}
        {!board && area === 'Match' && <p className="text-sm text-muted-foreground">
          Gäste und Bots gibst du auf deinem Gerät mit ein. Mitspieler mit Konto geben ihre Darts selbst ein – sie lädst du unter „Mitspieler einladen“ ein, oder ihr spielt zusammen unter „Am Board“.
        </p>}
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

      {lonelyBot && (
        <p role="status" className="text-sm text-warning">
          Es spielt noch niemand mit. {unaddedPlayers.length > 0
            ? 'Füge oben einen verbundenen Spieler oder einen Gast hinzu.'
            : 'Verbinde dich links unter „Mitspielen“ (QR-Code oder Anmeldung am Board) oder füge einen Gast hinzu.'}
        </p>
      )}
      {create.error && <p role="alert" className="text-sm text-destructive">{errorMessage(create.error)}</p>}
      <Button size="lg" className="md:self-end md:px-10" onClick={() => create.mutate()} disabled={create.isPending || entries.length === 0 || lonelyBot}>
        {create.isPending ? 'Startet …' : `${MODE_INFO[mode].label} starten`}
      </Button>
    </Card>
  )
}
