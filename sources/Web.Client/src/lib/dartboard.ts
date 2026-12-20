/** Geometrie der Dartscheibe für SVG (Mittelpunkt 0/0, 20 oben). Radien in SVG-Einheiten. */
export const BOARD_ORDER = [20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5]

export const RADII = {
  bullseye: 7,
  outerBull: 16,
  tripleInner: 86,
  tripleOuter: 98,
  doubleInner: 140,
  doubleOuter: 152,
  numbers: 163,
}

/** Normmaße in mm (wie BoardDimensions in der Kamera-App). Darin kommen die Lagen der Darts, y zeigt nach oben. */
export const BOARD_MM = {
  bullseye: 6.35,
  outerBull: 15.9,
  tripleInner: 99,
  tripleOuter: 107,
  doubleInner: 162,
  doubleOuter: 170,
}

export interface BoardPoint {
  x: number
  y: number
}

const STEP = Math.PI / 10

function point(r: number, a: number) {
  return `${(r * Math.sin(a)).toFixed(2)} ${(-r * Math.cos(a)).toFixed(2)}`
}

/** Ringsegment zwischen zwei Radien für das Segment an Position index (0 = 20). */
export function ringPath(index: number, r1: number, r2: number) {
  const a1 = (index - 0.5) * STEP
  const a2 = (index + 0.5) * STEP
  return `M${point(r1, a1)} L${point(r2, a1)} A${r2} ${r2} 0 0 1 ${point(r2, a2)} L${point(r1, a2)} A${r1} ${r1} 0 0 0 ${point(r1, a1)}Z`
}

export function labelPosition(index: number, r = RADII.numbers) {
  return { x: r * Math.sin(index * STEP), y: -r * Math.cos(index * STEP) }
}

/** Feld zu einer Lage in mm. */
export function fieldAt({ x, y }: BoardPoint): { segment: number; multiplier: 1 | 2 | 3 } {
  const r = Math.hypot(x, y)
  if (r <= BOARD_MM.bullseye) return { segment: 25, multiplier: 2 }
  if (r <= BOARD_MM.outerBull) return { segment: 25, multiplier: 1 }
  if (r > BOARD_MM.doubleOuter) return { segment: 0, multiplier: 1 }
  const index = (Math.round(Math.atan2(x, y) / STEP) + 20) % 20
  const multiplier = r >= BOARD_MM.doubleInner ? 2 : r >= BOARD_MM.tripleInner && r <= BOARD_MM.tripleOuter ? 3 : 1
  return { segment: BOARD_ORDER[index], multiplier }
}

/** Mitte eines Felds in mm, für Darts ohne bekannte Lage. */
export function fieldCenter(segment: number, multiplier: number): BoardPoint {
  if (segment === 25) return multiplier === 2 ? { x: 0, y: 0 } : { x: (BOARD_MM.bullseye + BOARD_MM.outerBull) / 2, y: 0 }
  const index = BOARD_ORDER.indexOf(segment)
  if (index < 0) return { x: 0, y: -(BOARD_MM.doubleOuter + 14) }
  const r = multiplier === 3 ? (BOARD_MM.tripleInner + BOARD_MM.tripleOuter) / 2
    : multiplier === 2 ? (BOARD_MM.doubleInner + BOARD_MM.doubleOuter) / 2
    : (BOARD_MM.tripleOuter + BOARD_MM.doubleInner) / 2
  return { x: r * Math.sin(index * STEP), y: r * Math.cos(index * STEP) }
}
