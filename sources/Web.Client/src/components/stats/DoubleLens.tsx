import type { CheckoutDoubleDto } from '@/api/types'
import { BoardFace } from '@/components/board/BoardFace'
import { BOARD_MM, BOARD_ORDER, fieldCenter, ringPath } from '@/lib/dartboard'
import { BarRows } from './BarRows'
import { fmtPct } from './format'

/** Halbe Kantenlänge des Ausschnitts in mm. */
const HALF = 58
/** Ab so vielen Fehlwürfen lohnt ein Hinweis. */
const MIN_MISSES = 5

const missesOf = (d: CheckoutDoubleDto) => d.attempts - d.hits

/** Felder rund um das Doppel, je mehr Fehlwürfe desto kräftiger gefärbt. */
function Zones({ double: d }: { double: CheckoutDoubleDto }) {
  const misses = Math.max(1, missesOf(d))
  const zone = (count: number) => ({ fill: 'var(--warning)', fillOpacity: count === 0 ? 0 : 0.12 + 0.55 * (count / misses), stroke: 'none' })
  const target = { fill: 'var(--success)', fillOpacity: 0.45, stroke: 'none' }
  if (d.segment === 25) {
    return (
      <>
        <circle r={BOARD_MM.outerBull} {...zone(d.missedInside)} />
        <circle r={BOARD_MM.bullseye} fill="var(--surface)" />
        <circle r={BOARD_MM.bullseye} {...target} />
      </>
    )
  }
  const i = BOARD_ORDER.indexOf(d.segment)
  return (
    <>
      <path d={ringPath(i, BOARD_MM.tripleOuter, BOARD_MM.doubleInner)} {...zone(d.missedInside)} />
      <path d={ringPath(i, BOARD_MM.doubleOuter, 196)} {...zone(d.missedOutside)} />
      {[i - 1, i + 1].map((n) => <path key={n} d={ringPath(n, BOARD_MM.tripleOuter, BOARD_MM.doubleOuter)} {...zone(d.missedOther)} />)}
      <path d={ringPath(i, BOARD_MM.doubleInner, BOARD_MM.doubleOuter)} {...target} />
    </>
  )
}

/** Ein Satz dazu, wohin die Fehlwürfe gehen; null, wenn die Daten nichts Klares hergeben. */
export function missHint(d: CheckoutDoubleDto): string | null {
  const misses = missesOf(d)
  if (d.deviation) {
    const { outwardMm: out, clockwiseMm: side } = d.deviation
    const i = BOARD_ORDER.indexOf(d.segment)
    const neighbour = BOARD_ORDER[(i + (side > 0 ? 1 : 19)) % 20]
    const parts = [
      Math.abs(out) >= 3 && `${Math.round(Math.abs(out))} mm zu weit ${out > 0 ? 'außen' : 'innen'}`,
      Math.abs(side) >= 3 && `${Math.round(Math.abs(side))} mm Richtung ${neighbour}`,
    ].filter(Boolean)
    return parts.length > 0 ? `Deine Darts landen typischerweise ${parts.join(' und ')}.` : 'Deine Darts liegen im Mittel genau auf dem Doppel, sie streuen nur.'
  }
  if (misses < MIN_MISSES || d.segment === 25) return null
  if (d.missedOutside / misses >= 0.5) return `${fmtPct(Math.round((d.missedOutside / misses) * 100))} der Fehlwürfe landen außen. Ziel etwas weiter nach innen.`
  if (d.missedInside / misses >= 0.5) return `${fmtPct(Math.round((d.missedInside / misses) * 100))} der Fehlwürfe landen innen. Ziel etwas weiter nach außen.`
  return null
}

/** Ausschnitt der Scheibe um ein Doppel mit den Versuchen darauf. */
export function DoubleLens({ double: d }: { double: CheckoutDoubleDto }) {
  const bull = d.segment === 25
  const c = fieldCenter(d.segment, 2)
  const misses = missesOf(d)
  const share = (n: number) => (misses === 0 ? 0 : (n / misses) * 100)
  const hint = missHint(d)
  const rows = [
    { label: bull ? '25er-Ring' : 'Innen', count: d.missedInside },
    { label: bull ? 'Daneben' : 'Außen', count: d.missedOutside },
    { label: 'Andere Felder', count: d.missedOther },
  ].filter((r) => !bull || r.label !== 'Daneben' || r.count > 0)

  return (
    <div className="flex flex-col gap-4 @xl:flex-row @xl:items-center">
      <svg viewBox={`${c.x - HALF} ${-c.y - HALF} ${2 * HALF} ${2 * HALF}`} className="mx-auto w-full max-w-64 shrink-0 rounded-lg bg-[#101210]" role="img"
        aria-label={`${d.label}: ${d.hits} Treffer, ${misses} Fehlwürfe, davon ${d.missedInside} innen und ${d.missedOutside} außen`}>
        <Zones double={d} />
        <BoardFace outline />
        {d.points.map((p, i) => (
          <circle key={i} cx={p.x} cy={-p.y} r={1.9} fill={p.isHit ? 'var(--success)' : 'var(--warning)'} stroke="#101210" strokeWidth={0.5} />
        ))}
      </svg>
      <div className="flex min-w-0 flex-1 flex-col gap-3">
        <h3 className="font-semibold">{misses === 0 ? `Keine Fehlwürfe auf ${d.label}` : `${misses} ${misses === 1 ? 'Fehlwurf' : 'Fehlwürfe'} auf ${d.label}`}</h3>
        {misses > 0 && <BarRows color="bg-warning" labelWidth="w-26 font-sans text-sm" rows={rows.map((r) => ({ label: r.label, percent: share(r.count), value: fmtPct(Math.round(share(r.count))), hint: `${r.count}` }))} />}
        {hint && <p className="text-sm">{hint}</p>}
        {d.points.length > 0 && <p className="text-xs text-subtle-foreground">{d.points.length} von {d.attempts} Darts mit genauer Lage von der Kamera</p>}
      </div>
    </div>
  )
}
