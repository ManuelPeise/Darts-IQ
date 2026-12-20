import type { GameKind, HeatmapDto, X01OverviewDto } from '@/api/types'

/** Bereiche der Statistik, überall in dieser Reihenfolge. */
export type Area = 'total' | 'training' | 'match'

export const AREAS: { value: Area; label: string; kind?: GameKind }[] = [
  { value: 'total', label: 'Gesamt' },
  { value: 'training', label: 'Training', kind: 'Training' },
  { value: 'match', label: 'Match', kind: 'Match' },
]

export const summaryOf = (overview: X01OverviewDto, area: Area) => overview[area]

/** Gesamt = Training + Match; erspart eine dritte Abfrage aller Darts. */
export function mergeHeatmaps(a: HeatmapDto, b: HeatmapDto): HeatmapDto {
  const totalDarts = a.totalDarts + b.totalDarts
  const cells = new Map(a.cells.map((c) => [c.label, { ...c }]))
  for (const c of b.cells) {
    const known = cells.get(c.label)
    if (known) {
      known.count += c.count
      known.withoutPosition += c.withoutPosition
    } else cells.set(c.label, { ...c })
  }
  return {
    totalDarts,
    misses: a.misses + b.misses,
    cells: [...cells.values()].map((c) => ({ ...c, percent: (c.count / totalDarts) * 100 })).sort((x, y) => y.count - x.count),
    points: [...a.points, ...b.points],
  }
}
