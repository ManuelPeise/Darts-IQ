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
