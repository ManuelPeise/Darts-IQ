import { Link } from 'react-router'
import { Trophy } from 'lucide-react'
import type { GameStateDto, ParticipantStateDto } from '@/api/types'
import { fmt1, fmtPct } from '@/components/stats/format'
import { Button } from '@/components/ui/button'
import { cn } from '@/lib/utils'
import { AREAS } from './areas'
import { participantName, ranking } from './modes'
import { threeDartAverage } from './stats'

function detail(state: GameStateDto, p: ParticipantStateDto) {
  switch (state.mode) {
    case 'X01':
      return `Legs ${p.legsWon} · Ø ${fmt1(threeDartAverage(state, p.id))}`
    case 'Cricket':
      return `Legs ${p.legsWon} · ${p.score ?? 0} Punkte`
    case 'AroundTheClock':
      return `${p.progress ?? 0}/21 Ziele`
    case 'Bobs27':
      return `${p.score ?? 0} Punkte · ${p.progress ?? 0}/21 Ziele`
    case 'SegmentTraining':
      return `${p.score ?? 0} Treffer · ${fmtPct(p.hitRate ?? 0)}`
  }
}

/** Endstand mit Platzierungen. */
export function ResultView({ state }: { state: GameStateDto }) {
  const ranked = ranking(state)
  const winner = ranked[0]

  return (
    <div className="flex flex-1 flex-col items-center justify-center gap-5 py-4 text-center">
      <Trophy className="size-14 text-success" aria-hidden="true" />
      <p className="font-display text-3xl font-bold">
        {state.participants.length === 1 ? 'Geschafft!' : `${winner ? participantName(winner) : 'Spiel'} gewinnt`}
      </p>
      {state.endReason === 'Forfeit' && <p className="-mt-3 text-muted-foreground">Der Gegner hat aufgegeben.</p>}
      {state.endReason === 'Timeout' && <p className="-mt-3 text-muted-foreground">Der Gegner war zu lange getrennt.</p>}
      <ol className="flex w-full max-w-sm flex-col gap-1.5 text-left">
        {ranked.map((p, i) => (
          <li key={p.id} className={cn('flex items-center gap-3 rounded-lg bg-surface px-3.5 py-2.5', i === 0 && 'ring-2 ring-success')}>
            <span className="w-6 font-display text-xl font-bold text-subtle-foreground">{i + 1}.</span>
            <span className="min-w-0 flex-1 truncate font-semibold">{participantName(p)}</span>
            <span className="text-sm text-muted-foreground">{detail(state, p)}</span>
          </li>
        ))}
      </ol>
      <div className="flex gap-2">
        <Button asChild size="lg"><Link to={AREAS[state.kind].path}>Neues Spiel</Link></Button>
        <Button asChild size="lg" variant="secondary"><Link to="/statistics">Statistiken</Link></Button>
      </div>
    </div>
  )
}
