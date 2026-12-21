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

/**
 * Naheliegende Alternativen: andere Ringe derselben Zahl, dann die Nachbarn im selben Ring.
 * reach 2 nimmt auch die übernächsten Nachbarn dazu (Fehler bei engen Gruppen liegen oft zwei Felder daneben).
 */
export function alternatives({ segment, multiplier }: Field, reach: 1 | 2 = 1): Field[] {
  if (segment === 0) return []
  if (segment === 25) return [{ segment: 25, multiplier: multiplier === 2 ? 1 : 2 }]
  const i = BOARD_ORDER.indexOf(segment)
  const at = (n: number) => BOARD_ORDER[(n + BOARD_ORDER.length) % BOARD_ORDER.length]
  return [
    ...([1, 2, 3] as const).filter((m) => m !== multiplier).map((m) => ({ segment, multiplier: m })),
    ...(reach === 2 ? [{ segment: at(i - 2), multiplier }] : []),
    { segment: at(i - 1), multiplier },
    { segment: at(i + 1), multiplier },
    ...(reach === 2 ? [{ segment: at(i + 2), multiplier }] : []),
  ]
}
