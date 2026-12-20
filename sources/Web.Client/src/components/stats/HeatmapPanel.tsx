import type { HeatmapDto } from '@/api/types'
import { cn } from '@/lib/utils'
import { AREAS, type Area } from './areas'
import { HeatmapBoard } from './HeatmapBoard'
import { fmtInt } from './format'

/** Heatmaps der drei Bereiche nebeneinander; auf schmalen Bildschirmen nur die des gewählten Bereichs. */
export function HeatmapPanel({ heatmaps, area }: { heatmaps: Record<Area, HeatmapDto>; area: Area }) {
  const { totalDarts, points } = heatmaps.total
  return (
    <div className="flex flex-col gap-5">
      <div className="grid gap-6 @3xl:grid-cols-3">
        {AREAS.map((a) => (
          <section key={a.value} aria-label={`Heatmap ${a.label}`} className={cn('flex-col gap-3 @3xl:flex', a.value === area ? 'flex' : 'hidden')}>
            <h3 className={cn('flex items-baseline justify-between gap-2 font-semibold', a.value === area && 'text-primary')}>
              {a.label}<span className="text-sm font-normal text-subtle-foreground tabular">{fmtInt(heatmaps[a.value].totalDarts)} Darts</span>
            </h3>
            <HeatmapBoard heatmap={heatmaps[a.value]} />
          </section>
        ))}
      </div>
      {totalDarts > 0 && (
        <div className="flex flex-col items-center gap-2">
          <div className="flex w-full max-w-64 items-center gap-2 text-xs text-muted-foreground" aria-hidden="true">
            selten<span className="h-2 flex-1 rounded-full bg-[linear-gradient(90deg,#1F9D55,#F2C93C,#D9363E)]" />häufig
          </div>
          <p className="text-center text-xs text-subtle-foreground">
            {points.length > 0
              ? `${fmtInt(points.length)} von ${fmtInt(totalDarts)} Darts mit genauer Lage von der Kamera. Die übrigen sind über ihr Feld verteilt.`
              : 'Noch ohne genaue Lage: Darts sind über ihr Feld verteilt. Mit der Kamera werden es einzelne Punkte.'}
          </p>
        </div>
      )}
    </div>
  )
}
