import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ChevronLeft, Target, Trophy } from 'lucide-react'
import { gameApi } from '@/api/game'
import type { GameStateDto, ThrowRejectReason, ThrowResponseDto } from '@/api/types'
import { Button } from '@/components/ui/button'
import { DartSlots } from '@/components/game/DartSlots'
import { Keypad, type Multiplier } from '@/components/game/Keypad'
import { ScoreCard } from '@/components/game/ScoreCard'
import { dartsInLeg, lastCompletedTurn, openTurn, threeDartAverage } from '@/components/game/stats'

const BOT_DELAY_MS = 700

const REJECT_TEXT: Record<ThrowRejectReason, string> = {
  InvalidDart: 'Ungültiger Dart.',
  UnknownParticipant: 'Unbekannter Spieler.',
  NotYourTurn: 'Dieser Spieler ist nicht am Zug.',
  GameFinished: 'Das Spiel ist beendet.',
  NothingToUndo: 'Nichts zum Zurücknehmen.',
  TurnLocked: 'Nur Darts der laufenden Aufnahme können zurückgenommen werden.',
  NothingToRedo: 'Nichts zum Wiederherstellen.',
}

export function GamePage() {
  const gameId = Number(useParams().gameId)
  const queryClient = useQueryClient()
  const queryKey = ['game', gameId]

  const game = useQuery({ queryKey, queryFn: () => gameApi.state(gameId), enabled: Number.isFinite(gameId) })
  const state = game.data

  const [multiplier, setMultiplier] = useState<Multiplier>(1)
  const [notice, setNotice] = useState<string | null>(null)

  // Jede Antwort (auch 409/422) enthält den aktuellen Spielstand → direkt übernehmen.
  const apply = (res: ThrowResponseDto) => {
    queryClient.setQueryData<GameStateDto>(queryKey, res.state)
    if (res.status === 'Rejected' && res.rejectReason) setNotice(REJECT_TEXT[res.rejectReason])
    else if (res.status === 'Conflict') setNotice('Der Spielstand wurde aktualisiert.')
    else setNotice(null)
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
  if (state.mode !== 'X01') return <Centered>Dieser Spielmodus kommt bald in den Client.</Centered>

  const busy = action.isPending
  const finished = state.status === 'Finished'
  const inputDisabled = busy || finished || state.isBotTurn
  const current = state.participants.find((p) => p.id === state.currentParticipantId)
  const turn = openTurn(state)
  const last = lastCompletedTurn(state)
  const lastName = state.participants.find((p) => p.id === last?.participantId)?.name
  const winner = state.participants.find((p) => p.id === state.winnerParticipantId)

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

  return (
    <main className="mx-auto flex h-dvh w-full max-w-lg flex-col gap-3.5 px-4 pt-4 pb-[max(1rem,env(safe-area-inset-bottom))]">
      <header className="flex items-center justify-between">
        <Button asChild variant="outline" size="icon" aria-label="Zurück zur Übersicht">
          <Link to="/"><ChevronLeft /></Link>
        </Button>
        <div className="text-center">
          <div className="text-xs tracking-[0.08em] text-muted-foreground uppercase">
            {state.x01?.startScore} · {state.x01?.outMode === 'Double' ? 'Double Out' : 'Straight Out'}
          </div>
          <div className="text-[15px] font-semibold">
            Leg {state.currentLegNumber} · First to {state.x01?.legsToWin}
          </div>
        </div>
        <div className="size-11" aria-hidden="true" />
      </header>

      <div className="grid grid-cols-2 gap-2.5">
        {state.participants.map((p) => (
          <ScoreCard
            key={p.id}
            participant={p}
            active={!finished && p.id === state.currentParticipantId}
            winner={p.id === state.winnerParticipantId}
            average={threeDartAverage(state, p.id)}
            dartsThisLeg={dartsInLeg(state, p.id)}
          />
        ))}
      </div>

      {finished ? (
        <div className="flex flex-1 flex-col items-center justify-center gap-4 text-center">
          <Trophy className="size-14 text-success" aria-hidden="true" />
          <p className="font-display text-3xl font-bold">{winner?.name ?? 'Spiel'} gewinnt</p>
          <Button asChild size="lg"><Link to="/">Neues Spiel</Link></Button>
        </div>
      ) : (
        <>
          <div className="flex min-h-12 items-center gap-2.5 rounded-lg bg-surface px-3.5 py-2.5" aria-live="polite">
            {state.suggestions.length > 0 ? (
              <>
                <Target className="size-[18px] shrink-0 text-success" aria-hidden="true" />
                <span className="text-[13px] text-muted-foreground">Checkout</span>
                <span className="truncate font-display text-lg font-bold text-success">
                  {state.suggestions[0].split(' ').join(' · ')}
                </span>
              </>
            ) : last ? (
              <span className="truncate text-[13px] text-muted-foreground">
                Letzte Aufnahme: <span className="font-semibold text-foreground">{lastName} {last.isBust ? 'Bust' : last.points}</span>{' '}
                ({last.darts.map((d) => d.label).join(' ')})
              </span>
            ) : (
              <span className="text-[13px] text-muted-foreground">{current?.name} beginnt.</span>
            )}
          </div>

          <DartSlots darts={turn?.darts ?? []} />

          {notice && <p role="status" className="-my-1 text-center text-sm text-warning">{notice}</p>}

          {state.isBotTurn ? (
            <div className="flex flex-1 items-center justify-center text-muted-foreground">Bot wirft …</div>
          ) : (
            <Keypad
              multiplier={multiplier}
              onMultiplierChange={setMultiplier}
              onDart={throwDart}
              onUndo={() => action.mutate(() => gameApi.undo(gameId, state.version))}
              onRedo={() => action.mutate(() => gameApi.redo(gameId, state.version))}
              canUndo={state.canUndo}
              canRedo={state.canRedo}
              disabled={inputDisabled}
            />
          )}
        </>
      )}
    </main>
  )
}

function Centered({ children }: { children: ReactNode }) {
  return <div className="grid h-full place-items-center px-6 text-center text-muted-foreground">{children}</div>
}
