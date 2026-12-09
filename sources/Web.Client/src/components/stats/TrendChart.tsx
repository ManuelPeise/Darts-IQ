import { useState } from 'react'
import type { StatisticsPeriod, TrendPointDto } from '@/api/types'
import { fmt1 } from './format'

const W = 640
const H = 240
const PAD = { top: 16, right: 16, bottom: 28, left: 36 }

function periodLabel(iso: string, period: StatisticsPeriod) {
  const d = new Date(iso)
  return period === 'Month'
    ? d.toLocaleDateString('de-DE', { month: 'short', year: '2-digit' })
    : d.toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit' })
}

/** Liniendiagramm 3-Dart-Average (rot) und First-9 (grün, gestrichelt). Antippen zeigt die Werte. */
export function TrendChart({ points, period }: { points: TrendPointDto[]; period: StatisticsPeriod }) {
  const [active, setActive] = useState<number | null>(null)

  if (points.length === 0) {
    return <p className="py-10 text-center text-muted-foreground">Noch keine X01-Legs in diesem Zeitraum.</p>
  }

  const values = points.flatMap((p) => [p.threeDartAverage, p.first9Average])
  const max = Math.max(20, Math.ceil(Math.max(...values) / 10) * 10)
  const min = Math.max(0, Math.floor(Math.min(...values) / 10) * 10 - 10)
  const innerW = W - PAD.left - PAD.right
  const innerH = H - PAD.top - PAD.bottom
  const x = (i: number) => PAD.left + (points.length === 1 ? innerW / 2 : (i / (points.length - 1)) * innerW)
  const y = (v: number) => PAD.top + innerH - ((v - min) / (max - min)) * innerH
  const line = (key: 'threeDartAverage' | 'first9Average') =>
    points.map((p, i) => `${i === 0 ? 'M' : 'L'}${x(i).toFixed(1)} ${y(p[key]).toFixed(1)}`).join(' ')
  const ticks = Array.from({ length: 5 }, (_, i) => min + ((max - min) / 4) * i)
  const labelEvery = Math.max(1, Math.ceil(points.length / 6))
  const shown = active ?? points.length - 1
  const sel = points[shown]

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap items-baseline gap-x-5 gap-y-1 text-sm" aria-live="polite">
        <span className="text-muted-foreground">{periodLabel(sel.periodStart, period)} · {sel.legs} Legs</span>
        <span><span className="mr-1.5 inline-block size-2.5 rounded-full bg-primary" />Ø <b className="font-display tabular">{fmt1(sel.threeDartAverage)}</b></span>
        <span><span className="mr-1.5 inline-block size-2.5 rounded-full bg-success" />First 9 <b className="font-display tabular">{fmt1(sel.first9Average)}</b></span>
      </div>
      <svg viewBox={`0 0 ${W} ${H}`} className="w-full touch-none select-none" role="img"
        aria-label={`Verlauf des 3-Dart-Average über ${points.length} Zeiträume, zuletzt ${fmt1(points.at(-1)!.threeDartAverage)}`}
        onPointerLeave={() => setActive(null)}
        onPointerMove={(e) => {
          const rect = e.currentTarget.getBoundingClientRect()
          const px = ((e.clientX - rect.left) / rect.width) * W
          const i = Math.round(((px - PAD.left) / innerW) * (points.length - 1))
          setActive(Math.min(points.length - 1, Math.max(0, i)))
        }}>
        {ticks.map((t) => (
          <g key={t}>
            <line x1={PAD.left} x2={W - PAD.right} y1={y(t)} y2={y(t)} stroke="var(--border)" strokeWidth="1" />
            <text x={PAD.left - 8} y={y(t)} fill="var(--subtle-foreground)" fontSize="11" textAnchor="end" dominantBaseline="middle">{Math.round(t)}</text>
          </g>
        ))}
        {points.map((p, i) =>
          i % labelEvery === 0 || i === points.length - 1 ? (
            <text key={p.periodStart} x={x(i)} y={H - 8} fill="var(--subtle-foreground)" fontSize="11" textAnchor="middle">
              {periodLabel(p.periodStart, period)}
            </text>
          ) : null,
        )}
        <line x1={x(shown)} x2={x(shown)} y1={PAD.top} y2={H - PAD.bottom} stroke="var(--border-strong)" strokeDasharray="3 3" />
        <path d={line('first9Average')} fill="none" stroke="var(--success)" strokeWidth="2.5" strokeDasharray="6 5" strokeLinejoin="round" />
        <path d={line('threeDartAverage')} fill="none" stroke="var(--primary)" strokeWidth="3" strokeLinejoin="round" strokeLinecap="round" />
        <circle cx={x(shown)} cy={y(sel.threeDartAverage)} r="5" fill="var(--primary)" stroke="var(--background)" strokeWidth="2" />
        <circle cx={x(shown)} cy={y(sel.first9Average)} r="4" fill="var(--success)" stroke="var(--background)" strokeWidth="2" />
      </svg>
    </div>
  )
}
