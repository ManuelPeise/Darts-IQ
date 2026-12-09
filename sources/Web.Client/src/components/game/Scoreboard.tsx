import type { GameStateDto } from '@/api/types'
import { fmtPct } from '@/components/stats/format'
import { CricketBoard } from './CricketBoard'
import { PlayerRow } from './PlayerRow'
import { ScoreCard } from './ScoreCard'
import { participantName, segmentLabel } from './modes'
import { dartsInLeg, formatAverage, threeDartAverage } from './stats'

/** Spielstand je Modus. */
export function Scoreboard({ state }: { state: GameStateDto }) {
  const finished = state.status === 'Finished'
  const isActive = (id: number) => !finished && id === state.currentParticipantId
  const isWinner = (id: number) => id === state.winnerParticipantId

  switch (state.mode) {
    case 'X01':
      if (state.participants.length <= 2) {
        return (
          <div className="grid grid-cols-2 gap-2.5">
            {state.participants.map((p) => (
              <ScoreCard key={p.id} participant={p} active={isActive(p.id)} winner={isWinner(p.id)}
                average={threeDartAverage(state, p.id)} dartsThisLeg={dartsInLeg(state, p.id)} />
            ))}
          </div>
        )
      }
      return (
        <div className="flex flex-col gap-1.5">
          {state.participants.map((p) => (
            <PlayerRow key={p.id} name={participantName(p)} active={isActive(p.id)} winner={isWinner(p.id)}
              sub={`Legs ${p.legsWon} · Ø ${formatAverage(threeDartAverage(state, p.id))}`} value={p.remaining ?? '–'} />
          ))}
        </div>
      )

    case 'Cricket':
      return <CricketBoard state={state} />

    case 'AroundTheClock':
      return (
        <div className="flex flex-col gap-1.5">
          {state.participants.map((p) => (
            <PlayerRow key={p.id} name={participantName(p)} active={isActive(p.id)} winner={isWinner(p.id)} done={p.isFinished}
              sub={`${p.progress ?? 0}/21 geschafft`} value={p.isFinished ? 'Fertig' : (p.target ?? '–')} />
          ))}
        </div>
      )

    case 'Bobs27':
      return (
        <div className="flex flex-col gap-1.5">
          {state.participants.map((p) => (
            <PlayerRow key={p.id} name={participantName(p)} active={isActive(p.id)} winner={isWinner(p.id)} done={p.isFinished && (p.score ?? 0) >= 0}
              sub={p.isFinished ? `Fertig · ${p.progress ?? 0}/21 Ziele` : `Ziel ${p.target ?? '–'} · ${p.progress ?? 0}/21`} value={p.score ?? 27} />
          ))}
        </div>
      )

    case 'SegmentTraining': {
      const s = state.segmentTraining
      const target = s ? segmentLabel(s.targetSegment, s.targetMultiplier) : '–'
      return (
        <div className="flex flex-col gap-1.5">
          {state.participants.map((p) => (
            <PlayerRow key={p.id} name={participantName(p)} active={isActive(p.id)} winner={isWinner(p.id)} done={p.isFinished}
              sub={`${target} · noch ${p.dartsRemaining ?? 0} Darts · ${fmtPct(p.hitRate ?? 0)}`} value={p.score ?? 0} />
          ))}
        </div>
      )
    }
  }
}

/** Zielfeld für die Markierung auf der Dartscheibe (Training). */
export function currentTarget(state: GameStateDto): { segment: number; multiplier: number } | undefined {
  if (state.mode === 'SegmentTraining' && state.segmentTraining) {
    return { segment: state.segmentTraining.targetSegment, multiplier: state.segmentTraining.targetMultiplier }
  }
  if (state.mode !== 'AroundTheClock' && state.mode !== 'Bobs27') return undefined
  const label = state.participants.find((p) => p.id === state.currentParticipantId)?.target
  if (!label) return undefined
  if (label === 'Bull') return { segment: 25, multiplier: state.mode === 'Bobs27' ? 2 : 1 }
  const m = /^([DT]?)(\d+)$/.exec(label)
  if (!m) return undefined
  return { segment: Number(m[2]), multiplier: m[1] === 'T' ? 3 : m[1] === 'D' ? 2 : 1 }
}
