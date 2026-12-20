import type { TrainingStatsDto } from '@/api/types'
import { StatTile } from './StatTile'
import { fmt1, fmtInt, fmtPct } from './format'

/** Alles außer X01. Modi ohne Spiele erscheinen nicht. */
export function ModesPanel({ stats: t }: { stats: TrainingStatsDto }) {
  const { bobs27, aroundTheClock: clock, cricket, segmentTraining } = t
  if (!bobs27.games && !clock.games && !cricket.legsPlayed && segmentTraining.length === 0) {
    return <p className="py-6 text-center text-muted-foreground">Noch keine anderen Modi gespielt.</p>
  }
  return (
    <div className="flex flex-col gap-4">
      <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-3">
        {cricket.legsPlayed > 0 && <StatTile nested label="Cricket MPR" value={fmt1(cricket.marksPerRound)} hint={`${cricket.legsWon}/${cricket.legsPlayed} Legs gewonnen`} />}
        {clock.games > 0 && <StatTile nested label="Around the Clock" value={clock.bestDarts ? `${clock.bestDarts} Darts` : '–'} hint={`${clock.completed}/${clock.games} geschafft`} />}
        {bobs27.games > 0 && <StatTile nested label="Bob's 27 Bestwert" value={fmtInt(bobs27.bestScore)} hint={`${bobs27.games} Spiele · Ø ${fmt1(bobs27.averageScore)}`} />}
      </div>
      {segmentTraining.length > 0 && (
        <ul className="divide-y divide-border">
          {segmentTraining.map((seg) => (
            <li key={seg.target} className="flex items-center gap-3 py-2.5">
              <span className="w-14 font-display text-lg font-bold">{seg.target}</span>
              <span className="flex-1 text-sm text-muted-foreground">{seg.sessions} Einheiten · {seg.hits}/{seg.darts}</span>
              <span className="text-right tabular">
                <b>{fmtPct(seg.hitRate)}</b>
                <span className="block text-xs text-subtle-foreground">best {fmtPct(seg.bestSessionHitRate)}</span>
              </span>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
