import { useEffect, useRef, useState, type PointerEvent } from 'react'
import { cn } from '@/lib/utils'
import { segmentLabel } from '@/components/game/modes'
import { fieldAt, type BoardPoint } from '@/lib/dartboard'
import { BoardFace } from './BoardFace'

export interface MapDart {
  id: number
  label: string
  /** Lage in mm, y nach oben. */
  at: BoardPoint
  /** Sicher (grün), sonst gelb. */
  sure: boolean
  /** Zählt nicht: blass. */
  faded?: boolean
}

interface DartMapProps {
  darts: MapDart[]
  selectedId?: number
  /** Darts lassen sich verschieben und auswählen. */
  editable: boolean
  /** Tippen auf die Scheibe ist gerade eine Eingabe (Dart setzen oder ausgewählten Dart versetzen). */
  placing: boolean
  onSelect?: (id: number) => void
  onMove?: (id: number, to: BoardPoint) => void
  onPlace?: (at: BoardPoint) => void
}

const LIMIT = 196
/** Bildschirm-Pixel, ab denen Ziehen statt Antippen gemeint ist. */
const DRAG_START_PX = 5

const clamp = (p: BoardPoint): BoardPoint => {
  const r = Math.hypot(p.x, p.y)
  return r <= LIMIT ? p : { x: (p.x / r) * LIMIT, y: (p.y / r) * LIMIT }
}
const name = (p: BoardPoint) => {
  const f = fieldAt(p)
  return f.segment === 0 ? 'Miss' : segmentLabel(f.segment, f.multiplier)
}

/** Dartscheibe mit den Darts als Punkte. Gezogen wird relativ zum Finger, damit er den Punkt nicht verdeckt. */
export function DartMap({ darts, selectedId, editable, placing, onSelect, onMove, onPlace }: DartMapProps) {
  const svg = useRef<SVGSVGElement>(null)
  const start = useRef<{ id: number; from: BoardPoint; client: BoardPoint } | null>(null)
  const [drag, setDrag] = useState<{ id: number; at: BoardPoint } | null>(null)
  // Nach dem Loslassen an der neuen Stelle bleiben, bis der Server den neuen Stand geliefert hat.
  const [dropped, setDropped] = useState(false)
  useEffect(() => {
    if (!dropped) return
    const timer = window.setTimeout(() => { setDrag(null); setDropped(false) }, 3000)
    return () => window.clearTimeout(timer)
  }, [dropped])
  useEffect(() => {
    setDropped((d) => { if (d) setDrag(null); return false })
  }, [darts.map((d) => `${d.id}:${d.at.x}:${d.at.y}`).join()])

  const toBoard = (clientX: number, clientY: number): BoardPoint => {
    const m = svg.current!.getScreenCTM()!.inverse()
    const p = new DOMPoint(clientX, clientY).matrixTransform(m)
    return { x: p.x, y: -p.y }
  }

  const down = (e: PointerEvent, dart: MapDart) => {
    if (!editable || dropped) return
    e.stopPropagation()
    svg.current!.setPointerCapture(e.pointerId)
    start.current = { id: dart.id, from: dart.at, client: { x: e.clientX, y: e.clientY } }
  }
  const move = (e: PointerEvent) => {
    const s = start.current
    if (!s) return
    if (!drag && Math.hypot(e.clientX - s.client.x, e.clientY - s.client.y) < DRAG_START_PX) return
    const a = toBoard(s.client.x, s.client.y)
    const b = toBoard(e.clientX, e.clientY)
    setDrag({ id: s.id, at: clamp({ x: s.from.x + b.x - a.x, y: s.from.y + b.y - a.y }) })
  }
  const up = (e: PointerEvent) => {
    const s = start.current
    start.current = null
    if (s) {
      if (drag) {
        setDropped(true)
        onMove?.(s.id, drag.at)
      } else onSelect?.(s.id)
    } else if (placing) onPlace?.(clamp(toBoard(e.clientX, e.clientY)))
  }

  return (
    <svg ref={svg} viewBox="-200 -200 400 400" role="group" aria-label="Dartscheibe mit den Darts der Aufnahme"
      className={cn('aspect-square h-full max-h-full w-auto max-w-full select-none', (editable || placing) && 'touch-none', placing && 'cursor-crosshair')}
      onPointerMove={move} onPointerUp={up} onPointerCancel={() => { start.current = null; setDrag(null) }}>
      <BoardFace />
      {/* Fängt Antippen neben den Punkten ab. */}
      <circle r={200} fill="transparent" />
      {darts.map((d, i) => {
        const dragging = drag?.id === d.id
        const at = dragging ? drag.at : d.at
        const text = dragging ? name(at) : d.label
        const color = d.sure ? 'var(--success)' : 'var(--warning)'
        return (
          <g key={d.id} transform={`translate(${at.x} ${-at.y})`} opacity={d.faded ? 0.45 : 1} role="button"
            aria-label={`Dart ${i + 1}: ${text}, ${d.sure ? 'sicher' : 'unsicher'}`} aria-pressed={selectedId === d.id}
            className={editable ? (dragging ? 'cursor-grabbing' : 'cursor-grab') : undefined} onPointerDown={(e) => down(e, d)}>
            {/* Größere Fläche für den Finger */}
            <circle r={18} fill="transparent" />
            {(selectedId === d.id || dragging) && <circle r={12} fill="none" stroke="#fff" strokeWidth={2} />}
            <circle r={8} fill={color} stroke="#0b0b0b" strokeWidth={2} />
            <text fontSize={9} fontWeight={800} fill="#0b0b0b" textAnchor="middle" dominantBaseline="central" pointerEvents="none">{i + 1}</text>
            {(selectedId === d.id || dragging) && (
              <g transform={`translate(0 ${at.y > 150 ? 28 : -26})`} pointerEvents="none">
                <rect x={-24} y={-11} width={48} height={22} rx={6} fill="#0b0b0b" opacity={0.9} />
                <text fontSize={15} fontWeight={700} fill="#fff" textAnchor="middle" dominantBaseline="central" fontFamily="var(--font-display)">{text}</text>
              </g>
            )}
          </g>
        )
      })}
    </svg>
  )
}
