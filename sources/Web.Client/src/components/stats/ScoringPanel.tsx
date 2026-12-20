import type { X01DetailsDto } from '@/api/types'
import { BarRows } from './BarRows'
import { fmt1, fmtInt, fmtPct } from './format'

const rangeLabel = (from: number, to: number) => (from === to ? `${from}` : from === 0 ? `bis ${to}` : `${from}–${to}`)

/** Wie die Aufnahmen ausfallen: Verteilung der Punkte und Schnitt je Dart. */
export function ScoringPanel({ details }: { details: X01DetailsDto }) {
  if (details.visits === 0) return <p className="py-6 text-center text-muted-foreground">Noch keine abgeschlossenen Legs.</p>
  const most = Math.max(1, ...details.scores.map((s) => s.count))
  return (
    <div className="flex flex-col gap-5">
      <BarRows color="bg-primary" labelWidth="w-18"
        rows={[...details.scores].reverse().map((s) => ({ label: rangeLabel(s.from, s.to), percent: (s.count / most) * 100, value: fmtInt(s.count), hint: fmtPct(s.percent) }))} />
      <dl className="grid grid-cols-4 gap-2 border-t border-border pt-4">
        {details.dartAverages.map((v, i) => (
          <div key={i}>
            <dt className="text-xs text-muted-foreground">{i + 1}. Dart</dt>
            <dd className="font-display text-xl font-bold tabular">{fmt1(v)}</dd>
          </div>
        ))}
        <div>
          <dt className="text-xs text-muted-foreground">Bust</dt>
          <dd className="font-display text-xl font-bold tabular">{fmtPct(details.bustRate)}</dd>
        </div>
      </dl>
    </div>
  )
}
