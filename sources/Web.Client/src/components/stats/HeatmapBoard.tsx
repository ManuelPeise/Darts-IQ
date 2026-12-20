import { useMemo } from 'react'
import type { HeatmapDto } from '@/api/types'
import { BoardFace } from '@/components/board/BoardFace'
import { BOARD_MM, fieldAt } from '@/lib/dartboard'
import { fmtInt, fmtPct } from './format'

/** Halbe Kantenlänge des Bilds in mm und Rastergröße der Dichte. */
const EXTENT = 200
const GRID = 200
const CELL = (2 * EXTENT) / GRID
/** Ausdehnung eines Treffers in mm: so groß, dass Gruppen zusammenwachsen, aber Triple und Single unterscheidbar bleiben. */
const SIGMA = 8
/** Darunter bleibt die Scheibe dunkel. */
const FLOOR = 0.04

/** Grün (selten) → Gelb → Rot (häufig). */
function color(t: number): [number, number, number] {
  const stops: [number, number, number][] = [[31, 157, 85], [242, 201, 60], [217, 54, 62]]
  const p = Math.min(0.9999, t) * 2
  const a = stops[Math.floor(p)]
  const b = stops[Math.floor(p) + 1]
  const f = p % 1
  return [a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f, a[2] + (b[2] - a[2]) * f]
}

const center = (i: number) => -EXTENT + (i + 0.5) * CELL

/** Rasterzellen je Feld, einmal berechnet: Darts ohne genaue Lage verteilen sich gleichmäßig über ihr Feld. */
let fieldCells: Map<string, number[]> | null = null
function cellsOfFields() {
  if (fieldCells) return fieldCells
  const map = new Map<string, number[]>()
  for (let row = 0; row < GRID; row++) for (let col = 0; col < GRID; col++) {
    const x = center(col)
    const y = -center(row)
    if (Math.hypot(x, y) > BOARD_MM.doubleOuter) continue
    const f = fieldAt({ x, y })
    const key = `${f.segment}:${f.multiplier}`
    const list = map.get(key)
    if (list) list.push(row * GRID + col)
    else map.set(key, [row * GRID + col])
  }
  return (fieldCells = map)
}

function blur(values: Float32Array) {
  const radius = Math.ceil((3 * SIGMA) / CELL)
  const kernel = Array.from({ length: 2 * radius + 1 }, (_, i) => Math.exp(-(((i - radius) * CELL) ** 2) / (2 * SIGMA ** 2)))
  const pass = (src: Float32Array, dx: number, dy: number) => {
    const out = new Float32Array(src.length)
    for (let y = 0; y < GRID; y++) for (let x = 0; x < GRID; x++) {
      const v = src[y * GRID + x]
      if (v === 0) continue
      for (let k = -radius; k <= radius; k++) {
        const nx = x + k * dx
        const ny = y + k * dy
        if (nx >= 0 && ny >= 0 && nx < GRID && ny < GRID) out[ny * GRID + nx] += v * kernel[k + radius]
      }
    }
    return out
  }
  return pass(pass(values, 1, 0), 0, 1)
}

function heatImage(heatmap: HeatmapDto): string {
  const hits = new Float32Array(GRID * GRID)
  for (const p of heatmap.points) {
    const col = Math.floor((p.x + EXTENT) / CELL)
    const row = Math.floor((EXTENT - p.y) / CELL)
    if (col >= 0 && row >= 0 && col < GRID && row < GRID) hits[row * GRID + col] += 1
  }
  for (const c of heatmap.cells) {
    const cells = cellsOfFields().get(`${c.segment}:${c.multiplier}`)
    if (cells) for (const i of cells) hits[i] += c.withoutPosition / cells.length
  }
  const density = blur(hits)
  const max = density.reduce((a, b) => Math.max(a, b), 0)
  const canvas = document.createElement('canvas')
  canvas.width = canvas.height = GRID
  const ctx = canvas.getContext('2d')
  if (!ctx || max === 0) return ''
  const image = ctx.createImageData(GRID, GRID)
  for (let i = 0; i < density.length; i++) {
    // Wurzel-Skala, damit neben der Lieblingsstelle auch seltenere Bereiche sichtbar bleiben.
    const t = Math.sqrt(density[i] / max)
    if (t < FLOOR) continue
    const [r, g, b] = color(t)
    image.data.set([r, g, b, 255 * Math.min(0.95, 0.15 + t * 1.6)], i * 4)
  }
  ctx.putImageData(image, 0, 0)
  return canvas.toDataURL()
}

/** Heatmap der Treffer: mit der Kamera erkannte Darts an ihrer genauen Lage, von Hand eingegebene über ihr Feld verteilt. */
export function HeatmapBoard({ heatmap }: { heatmap: HeatmapDto }) {
  const image = useMemo(() => heatImage(heatmap), [heatmap])
  if (heatmap.totalDarts === 0) {
    return <p className="py-10 text-center text-muted-foreground">Noch keine Darts in diesem Zeitraum.</p>
  }
  const top = heatmap.cells.slice(0, 5)
  const exact = heatmap.points.length

  return (
    <div className="flex flex-col gap-4">
      <svg viewBox="-200 -200 400 400" className="mx-auto w-full max-w-md" role="img"
        aria-label={`Heatmap über ${heatmap.totalDarts} Darts. Häufigstes Feld: ${top[0]?.label ?? '–'}`}>
        <circle r="196" fill="#101210" />
        {image && <image href={image} x={-EXTENT} y={-EXTENT} width={2 * EXTENT} height={2 * EXTENT} />}
        <BoardFace outline />
      </svg>
      <div className="mx-auto flex w-full max-w-64 items-center gap-2 text-xs text-muted-foreground" aria-hidden="true">
        selten<span className="h-2 flex-1 rounded-full bg-[linear-gradient(90deg,#1F9D55,#F2C93C,#D9363E)]" />häufig
      </div>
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
      <p className="text-center text-xs text-subtle-foreground">
        {exact > 0
          ? `${fmtInt(exact)} von ${fmtInt(heatmap.totalDarts)} Darts mit genauer Lage von der Kamera. Die übrigen sind über ihr Feld verteilt.`
          : 'Noch ohne genaue Lage: Darts sind über ihr Feld verteilt. Mit der Kamera werden es einzelne Punkte.'}
      </p>
    </div>
  )
}
