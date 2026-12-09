import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ChevronLeft, Keyboard, Target } from 'lucide-react'
import { gameApi } from '@/api/game'
import type { GameStateDto, ThrowRejectReason, ThrowResponseDto } from '@/api/types'
import { BoardInput } from '@/components/game/BoardInput'
import { DartSlots } from '@/components/game/DartSlots'
import { Keypad, type Multiplier } from '@/components/game/Keypad'
import { AREAS } from '@/components/game/areas'
import { MODE_INFO, isTrainingMode, participantName, segmentLabel } from '@/components/game/modes'
import { ResultView } from '@/components/game/ResultView'
import { Scoreboard, currentTarget } from '@/components/game/Scoreboard'
import { lastCompletedTurn, openTurn } from '@/components/game/stats'
import { Button } from '@/components/ui/button'

const BOT_DELAY_MS = 700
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

  const game = useQuery({ queryKey, queryFn: () => gameApi.state(gameId), enabled: Number.isFinite(gameId) })
  const state = game.data

  const [multiplier, setMultiplier] = useState<Multiplier>(1)
  const [notice, setNotice] = useState<string | null>(null)
  const [inputPref, setInputPref] = useState<InputMode | null>(readInputMode)

  const apply = (res: ThrowResponseDto) => {
    queryClient.setQueryData<GameStateDto>(queryKey, res.state)
    if (res.status === 'Rejected' && res.rejectReason) setNotice(REJECT_TEXT[res.rejectReason])
    else if (res.status === 'Conflict') setNotice('Der Spielstand wurde aktualisiert.')
    else setNotice(null)
    if (res.state.status === 'Finished') queryClient.invalidateQueries({ queryKey: ['games'] })
  }

  const action = useMutation({
    mutationFn: (run: () => Promise<ThrowResponseDto>) => run(),
    onSuccess: apply,
    onError: (err) => setNotice(err.message),
  })

  // Bot am Zug: einzeln werfen lassen, damit die Darts nacheinander erscheinen.
  const botTimer = useRef<number | undefined>(undefined)
  const botVersion = state?.isBotTurn && state.status === 'InProgress' ? state.version : null
  useEffect(() => {
    if (botVersion === null) return
    botTimer.current = window.setTimeout(() => {
      action.mutate(() => gameApi.botThrow(gameId, botVersion))
    }, BOT_DELAY_MS)
    return () => window.clearTimeout(botTimer.current)
  }, [botVersion, gameId])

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
  const inputDisabled = busy || finished || state.isBotTurn
  const current = state.participants.find((p) => p.id === state.currentParticipantId)
  const turn = openTurn(state)
  const last = lastCompletedTurn(state)
  const lastPlayer = state.participants.find((p) => p.id === last?.participantId)

  const throwDart = (segment: number, m: Multiplier) => {
    if (!current) return
    const dart = {
      throwId: crypto.randomUUID(),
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

  const info: ReactNode = (() => {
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
          <Link to={AREAS[state.kind].path}><ChevronLeft /></Link>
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
          <Button variant="outline" size="icon" onClick={toggleInput}
            aria-label={inputMode === 'board' ? 'Zur Tastatur wechseln' : 'Zur Dartscheibe wechseln'}>
            {inputMode === 'board' ? <Keyboard /> : <Target />}
          </Button>
        )}
      </header>

      {/* Mobil eine Spalte (Spielstand oben, Eingabe unten); ab lg zwei Spalten nebeneinander. */}
      <div className="flex min-h-0 flex-1 flex-col gap-3.5 lg:grid lg:grid-cols-[minmax(0,1fr)_minmax(0,1fr)] lg:gap-8 xl:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
        <div className="flex shrink-0 flex-col gap-3.5 lg:min-h-0 lg:overflow-y-auto">
          <div className="max-h-[40dvh] shrink-0 overflow-y-auto lg:max-h-none">
            <Scoreboard state={state} />
          </div>
          {!finished && (
            <>
              <div className="flex min-h-12 shrink-0 items-center gap-2.5 rounded-lg bg-surface px-3.5 py-2.5" aria-live="polite">{info}</div>
              <DartSlots darts={turn?.darts ?? []} />
              {notice && <p role="status" className="-my-1 text-center text-sm text-warning lg:my-0 lg:text-left">{notice}</p>}
            </>
          )}
        </div>

        <div className="flex min-h-0 flex-1 flex-col">
          {finished ? (
            <ResultView state={state} />
          ) : state.isBotTurn ? (
            <div className="flex flex-1 items-center justify-center text-muted-foreground">Bot wirft …</div>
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
