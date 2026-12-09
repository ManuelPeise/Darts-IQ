import type { ParticipantStateDto } from '@/api/types'
import { cn } from '@/lib/utils'
import { formatAverage } from './stats'

interface ScoreCardProps {
  participant: ParticipantStateDto
  active: boolean
  winner: boolean
  average: number | null
  dartsThisLeg: number
}

export function ScoreCard({ participant, active, winner, average, dartsThisLeg }: ScoreCardProps) {
  const name = participant.type === 'Bot' ? `Bot · Stufe ${participant.botLevel}` : participant.name
  return (
    <div
      aria-current={active ? 'true' : undefined}
      className={cn(
        'rounded-xl border-2 bg-surface p-3.5 transition-[border-color,opacity] duration-300',
        active ? 'border-primary' : 'border-border opacity-70',
        winner && 'border-success opacity-100',
      )}
    >
      <div className="flex items-baseline justify-between gap-2 text-[13px]">
        <span className="truncate font-semibold">{name}</span>
        <span className="shrink-0 text-muted-foreground">Legs {participant.legsWon}</span>
      </div>
      <div className="mt-2 font-display text-6xl leading-none font-bold tabular sm:text-7xl">
        {participant.remaining ?? '–'}
      </div>
      <div className="mt-1.5 text-xs text-muted-foreground">
        Ø {formatAverage(average)} · {dartsThisLeg} Darts
      </div>
    </div>
  )
}
