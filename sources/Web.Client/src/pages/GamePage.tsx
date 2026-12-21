import { useEffect, useState, type ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { CameraOff, ChevronLeft, Flag, Keyboard, Target, Volume2, VolumeX, WifiOff } from 'lucide-react'
import { cameraApi, cameraKeys } from '@/api/camera'
import { gameApi } from '@/api/game'
import type { CurrentVisitDto, GameInputMode, GameStateDto, ThrowRejectReason, ThrowResponseDto } from '@/api/types'
import { cameraStatus } from '@/components/camera/cameraStatus'
import { useCameraStatus, useCameraVisit } from '@/components/camera/useCamera'
import { EmptyBoardButton } from '@/components/camera/EmptyBoardButton'
import type { VisitEdit } from '@/components/camera/visit'
import { VisitPanel } from '@/components/camera/VisitPanel'
import { VisitSlots } from '@/components/camera/VisitSlots'
import { BoardInput } from '@/components/game/BoardInput'
import { DartSlots } from '@/components/game/DartSlots'
import { Keypad, type Multiplier } from '@/components/game/Keypad'
import { AREAS } from '@/components/game/areas'
import { MODE_INFO, isTrainingMode, participantName, segmentLabel } from '@/components/game/modes'
import { ResultView } from '@/components/game/ResultView'
import { Scoreboard, currentTarget } from '@/components/game/Scoreboard'
import { lastCompletedTurn, openTurn } from '@/components/game/stats'
import { Button } from '@/components/ui/button'
import { WaitingForOpponent } from '@/components/game/WaitingForOpponent'
import { errorMessage } from '@/api/client'
import { useAuth } from '@/auth/AuthContext'
import { useDevice } from '@/auth/useDevice'
import { useWakeLock } from '@/hooks/useWakeLock'
import { useGamePresence } from '@/live/useGamePresence'
import { useLiveStatus } from '@/live/useLiveStatus'
import type { BoardPoint } from '@/lib/dartboard'
import { cn, newId } from '@/lib/utils'
import { callerSupported, useCaller } from '@/components/game/useCaller'

/** Der Bot lässt sich Zeit wie ein Mensch: Seine Darts sollen zu sehen und die Ansagen zu verstehen sein. */
const BOT_DART_MS = 1500
/** Im Kamera-Spiel spricht das Handy; wann es fertig ist, weiß nur die App. So lange dauern Punkte und Aufruf ungefähr. */
const BOT_TURN_WITH_CAMERA_MS = 5000
/** Länger wartet der Bot nicht auf die Ansagen (z. B. Sprachausgabe blockiert). */
const BOT_MAX_WAIT_MS = 10_000
const INPUT_KEY = 'darts-iq.input'

type InputMode = 'keypad' | 'board'

const REJECT_TEXT: Record<ThrowRejectReason, string> = {
  InvalidDart: 'Ungültiger Dart.',
  UnknownParticipant: 'Unbekannter Spieler.',
  NotYourTurn: 'Dieser Spieler ist nicht am Zug.',
  GameFinished: 'Das Spiel ist beendet.',
  NothingToUndo: 'Nichts zum Zurücknehmen.',
  TurnLocked: 'Nur Darts der laufenden Aufnahme können zurückgenommen werden.',
  NothingToRedo: 'Nichts zum Wiederherstellen.',
}

function readInputMode(): InputMode | null {
  try {
    const v = localStorage.getItem(INPUT_KEY)
    return v === 'board' || v === 'keypad' ? v : null
  } catch {
    return null
  }
}

function subtitle(state: GameStateDto) {
  switch (state.mode) {
    case 'X01':
      return `${state.x01?.startScore} · ${state.x01?.outMode === 'Double' ? 'Double Out' : 'Straight Out'}`
    case 'Cricket':
      return 'Cricket'
    case 'SegmentTraining':
      return state.segmentTraining
        ? `${state.segmentTraining.dartCount} Darts auf ${segmentLabel(state.segmentTraining.targetSegment, state.segmentTraining.targetMultiplier)}`
        : MODE_INFO[state.mode].label
    default:
      return MODE_INFO[state.mode].label
  }
}

function title(state: GameStateDto) {
  if (state.mode === 'X01') return `Leg ${state.currentLegNumber} · First to ${state.x01?.legsToWin}`
  if (state.mode === 'Cricket') return `Leg ${state.currentLegNumber} · First to ${state.cricket?.legsToWin}`
  return MODE_INFO[state.mode].label
}

export function GamePage() {
  const gameId = Number(useParams().gameId)
  const queryClient = useQueryClient()
  const queryKey = ['game', gameId]

  const { user } = useAuth()
  const me = user?.id
  // Board-Modus: das Gerät gibt alle Darts der an ihm angelegten Spiele ein (die API prüft die Sitzungen).
  const { device } = useDevice()
  const deviceId = device?.deviceId
  const game = useQuery({
    queryKey,
    queryFn: async () => {
      const loaded = await gameApi.state(gameId)
      // Kam während des Ladens live ein neuerer Stand an, darf die ältere Antwort ihn nicht überschreiben.
      const cached = queryClient.getQueryData<GameStateDto>(queryKey)
      return cached && cached.version > loaded.version ? cached : loaded
    },
    enabled: Number.isFinite(gameId),
  })
  const state = game.data
  // Live: GameChanged ersetzt den Stand im Cache (LiveBridge); hier Anwesenheit und Verbindungsstatus.
  const presence = useGamePresence(gameId)
  const liveStatus = useLiveStatus()
  const [confirmForfeit, setConfirmForfeit] = useState(false)

  // Kamera am Board: laufende Aufnahme. Erst mit gameId gehört sie zu diesem Spiel und sperrt die Handeingabe.
  const camera = useCameraStatus(!!deviceId)
  const currentVisit = useCameraVisit(gameId, !!deviceId, !!camera?.isPaired)
  const visit = currentVisit?.activeGameId === gameId ? currentVisit.visit : undefined
  const visitOpen = visit?.gameId === gameId
  const automatic = state?.inputMode === 'Automatic'
  // Wegen eines Ausfalls auf Handeingabe umgestellt: Rückweg anbieten, sobald die Kamera wieder da ist.
  const [fellBack, setFellBack] = useState(false)
  const [edit, setEdit] = useState<VisitEdit>(null)
  // Neue Aufnahme oder gezogen: Auswahl verwerfen.
  useEffect(() => setEdit(null), [visit?.visitId, visit?.canCorrect])

  const [multiplier, setMultiplier] = useState<Multiplier>(1)
  const [notice, setNotice] = useState<string | null>(null)
  const [inputPref, setInputPref] = useState<InputMode | null>(readInputMode)

  const apply = (res: ThrowResponseDto) => {
    // Live kann schon ein neuerer Stand da sein (z. B. Kamera-Darts direkt nach dem Bot).
    queryClient.setQueryData<GameStateDto>(queryKey, (old) => (old && old.version > res.state.version ? old : res.state))
    if (res.status === 'Rejected' && res.rejectReason) setNotice(REJECT_TEXT[res.rejectReason])
    else if (res.status === 'Conflict') setNotice('Der Spielstand wurde aktualisiert.')
    else setNotice(null)
    if (res.state.status === 'Finished') queryClient.invalidateQueries({ queryKey: ['games'] })
  }

  const action = useMutation({
    mutationFn: (run: () => Promise<ThrowResponseDto>) => run(),
    onSuccess: apply,
    onError: (err) => {
      setNotice(err.message)
      // z. B. Kamera-Aufnahme gerade geöffnet: Anzeige nachziehen.
      if (deviceId) void queryClient.invalidateQueries({ queryKey: cameraKeys.visit })
    },
  })

  const visitAction = useMutation({
    mutationFn: (run: () => Promise<CurrentVisitDto>) => run(),
    onSuccess: (v) => {
      queryClient.setQueryData<CurrentVisitDto>(cameraKeys.visit, v)
      setEdit(null)
      setMultiplier(1)
      setNotice(null)
    },
    onError: (err) => {
      setNotice(errorMessage(err))
      void queryClient.invalidateQueries({ queryKey: cameraKeys.visit })
    },
    // Auch ohne Live-Verbindung den neuen Stand zeigen.
    onSettled: () => void queryClient.invalidateQueries({ queryKey }),
  })

  const switchInput = useMutation({
    mutationFn: (mode: GameInputMode) => gameApi.setInputMode(gameId, mode),
    onSuccess: (s) => {
      queryClient.setQueryData<GameStateDto>(queryKey, s)
      setFellBack(s.inputMode === 'Manual')
      setNotice(null)
    },
    onError: (err) => setNotice(errorMessage(err)),
  })

  const endGame = useMutation({
    mutationFn: (run: () => Promise<GameStateDto>) => run(),
    onSuccess: (s) => {
      queryClient.setQueryData<GameStateDto>(queryKey, s)
      queryClient.invalidateQueries({ queryKey: ['games'] })
      setConfirmForfeit(false)
    },
    onError: (err) => setNotice(errorMessage(err)),
  })

  // Caller am Board und bei Bot-Duellen; im Kamera-Spiel sagt nur die App an.
  const botsOnly = !!state && state.participants.every((p) => p.type === 'Bot')
  const caller = useCaller(state, !!deviceId || botsOnly)

  // Bot am Zug: einzeln werfen lassen (nur das Gerät des Erstellers – Bots gehören zu seinem Spiel).
  // Solange Kamera-Darts stecken, wartet der Bot: Sie sind noch korrigierbar.
  const botVersion = !visitOpen && state?.isBotTurn && state.status === 'InProgress' && (deviceId ? state.createdByDeviceId === deviceId : state.createdByUserId === me) ? state.version : null
  const [botAttempt, setBotAttempt] = useState(0)
  const botStartsTurn = state?.dartsInCurrentTurn === 0
  useEffect(() => {
    if (botVersion === null) return
    const timers: number[] = []
    let current = true
    const wait = (ms: number) => new Promise<void>((resolve) => timers.push(window.setTimeout(resolve, ms)))
    const run = async () => {
      // Vor der Aufnahme erst ausreden lassen: Punkte des Vorgängers und den Aufruf des Bots.
      if (botStartsTurn && automatic) await wait(BOT_TURN_WITH_CAMERA_MS - BOT_DART_MS)
      else if (botStartsTurn && caller.speaks) await Promise.race([caller.idle(), wait(BOT_MAX_WAIT_MS)])
      if (current) await wait(BOT_DART_MS)
      // Nach einem Fehler (z. B. WLAN kurz weg) erneut versuchen, sonst bliebe das Spiel beim Bot stehen.
      if (current) action.mutate(() => gameApi.botThrow(gameId, botVersion), { onError: () => setBotAttempt((n) => n + 1) })
    }
    void run()
    return () => {
      current = false
      timers.forEach((t) => window.clearTimeout(t))
    }
  }, [botVersion, gameId, botAttempt])
  // Am Board während des Spiels nicht in den Standby gehen.
  useWakeLock(!!deviceId)

  if (game.isLoading) return <Centered>Lädt …</Centered>
  if (game.error || !state) return <Centered>Spiel nicht gefunden.</Centered>

  // Ohne gespeicherte Wahl: Training mit der Dartscheibe, sonst Tastatur.
  const inputMode: InputMode = inputPref ?? (isTrainingMode(state.mode) ? 'board' : 'keypad')
  const toggleInput = () => {
    const next: InputMode = inputMode === 'board' ? 'keypad' : 'board'
    setInputPref(next)
    try {
      localStorage.setItem(INPUT_KEY, next)
    } catch {
      // ohne Speicher gilt die Wahl nur bis zum Neuladen
    }
  }

  const busy = action.isPending
  const finished = state.status === 'Finished'
  const current = state.participants.find((p) => p.id === state.currentParticipantId)
  // Jeder gibt seine eigenen Darts ein; Gäste und Bots der Ersteller (wie GameLogic.MayEnterFor).
  const mayEnter = !!current && (deviceId
    ? state.createdByDeviceId === deviceId
    : current.type === 'User' ? current.userId === me : state.createdByUserId === me)
  const inputDisabled = busy || finished || state.isBotTurn || !mayEnter
  const members = state.participants.filter((p) => p.type === 'User')
  const isDuelVsMember = state.participants.length === 2 && members.length === 2 && members.some((p) => p.userId === me)
  const turn = openTurn(state)
  const last = lastCompletedTurn(state)
  const lastPlayer = state.participants.find((p) => p.id === last?.participantId)

  const throwDart = (segment: number, m: Multiplier) => {
    if (!current) return
    const dart = {
      throwId: newId(),
      participantId: current.id,
      expectedVersion: state.version,
      segment,
      multiplier: segment === 0 ? 1 : m,
    }
    setMultiplier(1)
    action.mutate(() => gameApi.throwDart(gameId, dart))
  }
  const undo = () => action.mutate(() => gameApi.undo(gameId, state.version))
  const redo = () => action.mutate(() => gameApi.redo(gameId, state.version))

  const withPosition = (f: { segment: number; multiplier: Multiplier }, at?: BoardPoint) =>
    ({ segment: f.segment, multiplier: f.multiplier, ...(at && { positionXMm: at.x, positionYMm: at.y }) })
  const visitPlayer = state.participants.find((p) => p.id === visit?.participantId)
  const cameraInfo = camera?.isPaired ? cameraStatus(camera) : null

  const info: ReactNode = (() => {
    if (visitOpen && visitPlayer && state.mode !== 'X01') {
      return <span className="text-[13px] text-muted-foreground">Aufnahme von {participantName(visitPlayer)}</span>
    }
    if (visitOpen && visitPlayer && (visit.missingDarts === 0 || !visit.canCorrect)) {
      return (
        <span className="text-[13px] text-muted-foreground">
          Aufnahme von {participantName(visitPlayer)} – {visit.status === 'AwaitingReview' ? 'bitte prüfen' : visit.canCorrect ? 'noch nicht bestätigt' : 'unvollständig'}
        </span>
      )
    }
    if (state.mode === 'X01' && state.suggestions.length > 0) {
      return (
        <>
          <Target className="size-[18px] shrink-0 text-success" aria-hidden="true" />
          <span className="text-[13px] text-muted-foreground">Checkout</span>
          <span className="truncate font-display text-lg font-bold text-success">{state.suggestions[0].split(' ').join(' · ')}</span>
        </>
      )
    }
    if ((state.mode === 'AroundTheClock' || state.mode === 'Bobs27') && current?.target) {
      return (
        <>
          <Target className="size-[18px] shrink-0 text-success" aria-hidden="true" />
          <span className="text-[13px] text-muted-foreground">{participantName(current)} · Ziel</span>
          <span className="font-display text-lg font-bold text-success">{current.target}</span>
        </>
      )
    }
    if (last && lastPlayer) {
      return (
        <span className="truncate text-[13px] text-muted-foreground">
          Letzte Aufnahme: <span className="font-semibold text-foreground">{participantName(lastPlayer)} {last.isBust ? 'Bust' : last.points}</span>{' '}
          ({last.darts.map((d) => d.label).join(' ')})
        </span>
      )
    }
    return <span className="text-[13px] text-muted-foreground">{current ? `${participantName(current)} beginnt.` : ''}</span>
  })()

  return (
    <main className="page flex h-dvh flex-col gap-3.5 pt-[max(1rem,env(safe-area-inset-top))] pb-[max(1rem,env(safe-area-inset-bottom))] lg:gap-6 lg:py-6">
      <header className="flex items-center justify-between gap-2">
        <Button asChild variant="outline" size="icon" aria-label={`Zurück zu ${AREAS[state.kind].label}`}>
          <Link to={deviceId ? '/board' : AREAS[state.kind].path}><ChevronLeft /></Link>
        </Button>
        <div className="min-w-0 text-center">
          <div className="flex items-center justify-center gap-2 truncate text-xs tracking-[0.08em] text-muted-foreground uppercase">
            <span className="rounded-sm bg-surface-3 px-1.5 py-0.5 font-semibold text-foreground">{AREAS[state.kind].label}</span>
            <span className="truncate">{subtitle(state)}</span>
          </div>
          <div className="truncate text-[15px] font-semibold">{title(state)}</div>
        </div>
        {finished ? (
          <div className="size-11" aria-hidden="true" />
        ) : (
          <div className="flex gap-2">
            {isDuelVsMember && (
              <Button variant="outline" size="icon" aria-label="Aufgeben" onClick={() => setConfirmForfeit(true)}>
                <Flag />
              </Button>
            )}
            {(deviceId || botsOnly) && callerSupported && !automatic && (
              <Button variant="outline" size="icon" onClick={caller.toggle} aria-pressed={caller.enabled}
                aria-label={caller.enabled ? 'Caller ausschalten' : 'Caller einschalten'}>
                {caller.enabled ? <Volume2 /> : <VolumeX />}
              </Button>
            )}
            {!automatic && (
              <Button variant="outline" size="icon" onClick={toggleInput}
                aria-label={inputMode === 'board' ? 'Zur Tastatur wechseln' : 'Zur Dartscheibe wechseln'}>
                {inputMode === 'board' ? <Keyboard /> : <Target />}
              </Button>
            )}
          </div>
        )}
      </header>

      {liveStatus === 'reconnecting' && (
        <p role="status" className="-mb-1 flex items-center justify-center gap-2 rounded-md bg-surface px-3 py-1.5 text-sm text-warning">
          <WifiOff className="size-4" aria-hidden="true" /> Verbindung wird wiederhergestellt …
        </p>
      )}

      {automatic && !finished && (!cameraInfo || cameraInfo.tone !== 'ok') && (
        <div role="status" className="-mb-1 flex flex-wrap items-center justify-center gap-x-3 gap-y-1 rounded-md bg-surface px-3 py-1.5 text-sm text-warning">
          <span className="flex items-center gap-2">
            <CameraOff className="size-4 shrink-0" aria-hidden="true" /> Kamera: {cameraInfo?.text ?? 'Nicht mehr gekoppelt'}
          </span>
          {cameraInfo && camera?.state === 'WaitingForEmpty' && (
            <EmptyBoardButton onError={setNotice} />
          )}
          {cameraInfo?.tone !== 'busy' && (visitOpen
            ? <span>Zum Umstellen zuerst die Aufnahme abschließen.</span>
            : <Button variant="outline" className="h-9 px-4 text-sm" disabled={switchInput.isPending} onClick={() => switchInput.mutate('Manual')}>Auf Handeingabe umstellen</Button>)}
        </div>
      )}
      {fellBack && !automatic && !finished && cameraInfo?.tone === 'ok' && (
        <div role="status" className="-mb-1 flex flex-wrap items-center justify-center gap-x-3 gap-y-1 rounded-md bg-surface px-3 py-1.5 text-sm text-muted-foreground">
          Die Kamera ist wieder da.
          <Button variant="outline" className="h-9 px-4 text-sm" disabled={switchInput.isPending} onClick={() => switchInput.mutate('Automatic')}>Wieder mit Kamera zählen</Button>
        </div>
      )}

      {confirmForfeit && !finished && (
        <div role="alertdialog" aria-label="Spiel aufgeben" className="flex flex-wrap items-center gap-3 rounded-lg border border-primary bg-surface px-4 py-3">
          <p className="flex-1 font-semibold">Wirklich aufgeben? Dein Gegner gewinnt.</p>
          <Button variant="ghost" onClick={() => setConfirmForfeit(false)}>Weiterspielen</Button>
          <Button disabled={endGame.isPending} onClick={() => endGame.mutate(() => gameApi.forfeit(gameId))}>Aufgeben</Button>
        </div>
      )}

      {/* Mobil eine Spalte (Spielstand oben, Eingabe unten); ab lg zwei Spalten nebeneinander. */}
      <div className={cn('flex min-h-0 flex-1 flex-col gap-3.5 lg:grid lg:grid-cols-[minmax(0,1fr)_minmax(0,1fr)] lg:gap-8',
        automatic && !finished ? 'xl:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]' : 'xl:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]')}>
        <div className="flex shrink-0 flex-col gap-3.5 lg:min-h-0 lg:overflow-y-auto">
          <div className={cn('shrink-0 overflow-y-auto lg:max-h-none', automatic ? 'max-h-[26dvh]' : 'max-h-[40dvh]')}>
            <Scoreboard state={state} />
          </div>
          {!finished && (
            <>
              {/* Beim Korrigieren braucht die Tastatur auf dem Handy den Platz. */}
              <div className={cn('flex min-h-12 shrink-0 items-center gap-2.5 rounded-lg bg-surface px-3.5 py-2.5', visitOpen && (edit || !visit.canCorrect) && 'max-lg:hidden')} aria-live="polite">{info}</div>
              {visit && visit.darts.length > 0
                ? <VisitSlots visit={visit} edit={edit} onEdit={setEdit} disabled={visitAction.isPending} />
                : <DartSlots darts={turn?.darts ?? []} />}
              {notice && <p role="status" className="-my-1 text-center text-sm text-warning lg:my-0 lg:text-left">{notice}</p>}
            </>
          )}
        </div>

        <div className="flex min-h-0 flex-1 flex-col">
          {finished ? (
            <ResultView state={state} />
          ) : automatic && deviceId ? (
            <VisitPanel
              current={currentVisit}
              visit={visit}
              playerName={visitPlayer && participantName(visitPlayer)}
              botTurn={state.participants.find((p) => p.id === (turn ?? last)?.participantId)?.type === 'Bot' ? turn ?? last : undefined}
              waitingFor={current && participantName(current)}
              edit={edit}
              onEdit={setEdit}
              busy={visitAction.isPending || busy}
              onCorrect={(id, f, at) => visitAction.mutate(() => cameraApi.correct(id, withPosition(f, at)))}
              onRemove={(id) => visitAction.mutate(() => cameraApi.removeDart(id))}
              onAdd={(f, index, at) => visit && visitAction.mutate(() => cameraApi.add(visit.visitId, withPosition(f, at), index))}
              onClose={() => visit && visitAction.mutate(() => cameraApi.close(visit.visitId))}
              onConfirm={() => visit && visitAction.mutate(() => cameraApi.confirm(visit.visitId))}
              onManual={inputDisabled ? undefined : (f) => { setEdit(null); throwDart(f.segment, f.multiplier) }}
              onUndo={undo}
              onRedo={redo}
              canUndo={state.canUndo}
              canRedo={state.canRedo}
            />
          ) : state.isBotTurn ? (
            <div className="flex flex-1 items-center justify-center text-muted-foreground">Bot wirft …</div>
          ) : !mayEnter && current ? (
            <WaitingForOpponent
              player={current}
              presence={current.userId ? presence[current.userId] : undefined}
              canClaim={isDuelVsMember && current.type === 'User'}
              claiming={endGame.isPending}
              onClaim={() => endGame.mutate(() => gameApi.claimTimeoutWin(gameId))}
            />
          ) : inputMode === 'board' ? (
            <BoardInput onDart={throwDart} onUndo={undo} onRedo={redo} canUndo={state.canUndo} canRedo={state.canRedo}
              disabled={inputDisabled} target={currentTarget(state)} />
          ) : (
            <Keypad multiplier={multiplier} onMultiplierChange={setMultiplier} onDart={throwDart} onUndo={undo} onRedo={redo}
              canUndo={state.canUndo} canRedo={state.canRedo} disabled={inputDisabled} />
          )}
        </div>
      </div>
    </main>
  )
}

function Centered({ children }: { children: ReactNode }) {
  return <div className="grid h-full place-items-center px-6 text-center text-muted-foreground">{children}</div>
}
