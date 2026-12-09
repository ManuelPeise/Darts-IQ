import type { HeatmapDto } from '@/api/types'
import { BOARD_ORDER, RADII, labelPosition, ringPath } from '@/lib/dartboard'
import { fmtPct } from './format'

/** Dartscheibe, deren Felder nach Trefferhäufigkeit eingefärbt sind (Board-Rot, je heller desto seltener). */
export function HeatmapBoard({ heatmap }: { heatmap: HeatmapDto }) {
  if (heatmap.totalDarts === 0) {
    return <p className="py-10 text-center text-muted-foreground">Noch keine Darts in diesem Zeitraum.</p>
  }

  const counts = new Map(heatmap.cells.map((c) => [`${c.segment}:${c.multiplier}`, c.count]))
  const max = Math.max(1, ...heatmap.cells.map((c) => c.count))
  const fill = (segment: number, multiplier: number) => {
    const n = counts.get(`${segment}:${multiplier}`) ?? 0
    if (n === 0) return 'var(--surface-2)'
    // Wurzel-Skala, damit auch seltene Felder sichtbar bleiben.
    const t = Math.sqrt(n / max)
    return `color-mix(in oklab, var(--primary) ${Math.round(15 + t * 85)}%, var(--surface-2))`
  }
  const top = heatmap.cells.slice(0, 5)

  return (
    <div className="flex flex-col gap-4">
      <svg viewBox="-172 -172 344 344" className="mx-auto w-full max-w-md" role="img"
        aria-label={`Heatmap über ${heatmap.totalDarts} Darts. Häufigstes Feld: ${top[0]?.label ?? '–'}`}>
        <circle r="170" fill="var(--surface)" />
        {BOARD_ORDER.map((n, i) => {
          const pos = labelPosition(i)
          return (
            <g key={n} stroke="var(--background)" strokeWidth="1">
              <path d={ringPath(i, RADII.doubleInner, RADII.doubleOuter)} fill={fill(n, 2)} />
              <path d={ringPath(i, RADII.tripleOuter, RADII.doubleInner)} fill={fill(n, 1)} />
              <path d={ringPath(i, RADII.tripleInner, RADII.tripleOuter)} fill={fill(n, 3)} />
              <path d={ringPath(i, RADII.outerBull, RADII.tripleInner)} fill={fill(n, 1)} />
              <text x={pos.x} y={pos.y} fill="var(--muted-foreground)" stroke="none" fontSize="13" fontWeight="700"
                textAnchor="middle" dominantBaseline="middle" fontFamily="var(--font-display)">{n}</text>
            </g>
          )
        })}
        <circle r={RADII.outerBull} fill={fill(25, 1)} stroke="var(--background)" />
        <circle r={RADII.bullseye} fill={fill(25, 2)} stroke="var(--background)" />
      </svg>
      <div className="flex flex-wrap justify-center gap-2 text-sm">
        {top.map((c) => (
          <span key={c.label} className="rounded-full bg-surface-2 px-3 py-1">
            <b className="font-display">{c.label}</b> <span className="text-muted-foreground">{fmtPct(c.percent)}</span>
          </span>
        ))}
        <span className="rounded-full bg-surface-2 px-3 py-1 text-muted-foreground">
          Miss {fmtPct(heatmap.totalDarts ? (heatmap.misses / heatmap.totalDarts) * 100 : 0)}
        </span>
      </div>
    </div>
  )
}
