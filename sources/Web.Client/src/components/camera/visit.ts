import type { VisitDartDto } from '@/api/types'
import { BOARD_ORDER } from '@/lib/dartboard'

/** Was am Board gerade bearbeitet wird: ein erkannter Dart oder ein Nachtrag. */
export type VisitEdit = { kind: 'dart'; detectionId: number } | { kind: 'add' } | null

/** Als „kein Dart“ markierte Erkennungen nicht mehr zeigen. */
export const visibleDarts = (darts: VisitDartDto[]) => darts.filter((d) => d.outcome !== 'Removed')

export interface Field {
  segment: number
  multiplier: 1 | 2 | 3
}

/** Naheliegende Alternativen: andere Ringe derselben Zahl, dann die Nachbarn im selben Ring. */
export function alternatives({ segment, multiplier }: Field): Field[] {
  if (segment === 0) return []
  if (segment === 25) return [{ segment: 25, multiplier: multiplier === 2 ? 1 : 2 }]
  const i = BOARD_ORDER.indexOf(segment)
  const at = (n: number) => BOARD_ORDER[(n + BOARD_ORDER.length) % BOARD_ORDER.length]
  return [
    ...([1, 2, 3] as const).filter((m) => m !== multiplier).map((m) => ({ segment, multiplier: m })),
    { segment: at(i - 1), multiplier },
    { segment: at(i + 1), multiplier },
  ]
}
