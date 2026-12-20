import { useEffect, useRef, useState } from 'react'
import type { StatisticsPeriod, TrendPointDto } from '@/api/types'
import { fmt1, fmtPct } from './format'

const PAD = { top: 16, right: 22, bottom: 28, left: 36 }

/** Runde Achsenwerte mit höchstens fünf Abständen. */
function axis(values: number[], minTop: number) {
  const top = Math.max(minTop, ...values)
  const low = Math.min(...values)
  const step = [5, 10, 20, 25, 50].find((s) => (Math.ceil(top / s) - Math.floor(low / s)) <= 5) ?? 50
  const min = Math.floor(low / step) * step
  const max = Math.max(min + step, Math.ceil(top / step) * step)
  return { min, max, ticks: Array.from({ length: Math.round((max - min) / step) + 1 }, (_, i) => min + i * step) }
}

function periodLabel(iso: string, period: StatisticsPeriod) {
  const d = new Date(iso)
  return period === 'Month'
    ? d.toLocaleDateString('de-DE', { month: 'short', year: '2-digit' })
    : d.toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit' })
}

export type TrendMetric = 'average' | 'checkout'

type Series = { key: 'threeDartAverage' | 'first9Average' | 'checkoutRate'; label: string; color: string; dot: string; dashed?: boolean }

const SERIES: Record<TrendMetric, Series[]> = {
  average: [
    { key: 'first9Average', label: 'First 9', color: 'var(--success)', dot: 'bg-success', dashed: true },
    { key: 'threeDartAverage', label: 'Ø', color: 'var(--primary)', dot: 'bg-primary' },
  ],
  checkout: [{ key: 'checkoutRate', label: 'Checkout', color: 'var(--success)', dot: 'bg-success' }],
}

/** Liniendiagramm der Averages oder der Checkout-Quote. Antippen zeigt die Werte. */
export function TrendChart({ points, period, metric = 'average' }: { points: TrendPointDto[]; period: StatisticsPeriod; metric?: TrendMetric }) {
  const [active, setActive] = useState<number | null>(null)
  // In echter Breite zeichnen, damit die Schrift auf dem Handy nicht mitschrumpft
  const box = useRef<HTMLDivElement>(null)
  const [width, setWidth] = useState(0)
  const hasPoints = points.length > 0
  useEffect(() => {
    if (!hasPoints || !box.current) return
    const observer = new ResizeObserver(([entry]) => setWidth(Math.round(entry.contentRect.width)))
    observer.observe(box.current)
    return () => observer.disconnect()
  }, [hasPoints])

  if (!hasPoints) {
    return <p className="py-10 text-center text-muted-foreground">Noch keine X01-Legs in diesem Zeitraum.</p>
  }

  const series = SERIES[metric]
  const format = metric === 'checkout' ? fmtPct : fmt1
  const values = points.flatMap((p) => series.map((s) => p[s.key]))
  const { min, max, ticks } = axis(values, 20)
  const W = Math.max(240, width)
  const H = W < 600 ? 220 : 280
  const innerW = W - PAD.left - PAD.right
  const innerH = H - PAD.top - PAD.bottom
  const x = (i: number) => PAD.left + (points.length === 1 ? innerW / 2 : (i / (points.length - 1)) * innerW)
  const y = (v: number) => PAD.top + innerH - ((v - min) / (max - min)) * innerH
  const line = (key: Series['key']) =>
    points.map((p, i) => `${i === 0 ? 'M' : 'L'}${x(i).toFixed(1)} ${y(p[key]).toFixed(1)}`).join(' ')
  const labelEvery = Math.max(1, Math.ceil(points.length / Math.max(2, Math.floor(innerW / 75))))
  const shown = active ?? points.length - 1
  const sel = points[shown]

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap items-baseline gap-x-5 gap-y-1 text-sm" aria-live="polite">
        <span className="text-muted-foreground">{periodLabel(sel.periodStart, period)} · {sel.legs} Legs</span>
        {[...series].reverse().map((s) => (
          <span key={s.key}><span className={`mr-1.5 inline-block size-2.5 rounded-full ${s.dot}`} />{s.label} <b className="font-display tabular">{format(sel[s.key])}</b></span>
        ))}
      </div>
      <div ref={box} style={{ minHeight: H }}>
      {width > 0 && <svg viewBox={`0 0 ${W} ${H}`} className="block w-full touch-pan-y select-none" role="img"
        aria-label={`Verlauf ${metric === 'checkout' ? 'der Checkout-Quote' : 'des 3-Dart-Average'} über ${points.length} Zeiträume, zuletzt ${format(points.at(-1)![series.at(-1)!.key])}`}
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
            <text x={PAD.left - 8} y={y(t)} fill="var(--subtle-foreground)" fontSize="11" textAnchor="end" dominantBaseline="middle">{t}</text>
          </g>
        ))}
        {points.map((p, i) =>
          (points.length - 1 - i) % labelEvery === 0 ? (
            <text key={p.periodStart} x={x(i)} y={H - 8} fill="var(--subtle-foreground)" fontSize="11" textAnchor="middle">
              {periodLabel(p.periodStart, period)}
            </text>
          ) : null,
        )}
        <line x1={x(shown)} x2={x(shown)} y1={PAD.top} y2={H - PAD.bottom} stroke="var(--border-strong)" strokeDasharray="3 3" />
        {series.map((s) => (
          <path key={s.key} d={line(s.key)} fill="none" stroke={s.color} strokeWidth={s.dashed ? 2.5 : 3} strokeDasharray={s.dashed ? '6 5' : undefined} strokeLinejoin="round" />
        ))}
        {series.map((s) => <circle key={s.key} cx={x(shown)} cy={y(sel[s.key])} r="5" fill={s.color} stroke="var(--background)" strokeWidth="2" />)}
      </svg>}
      </div>
    </div>
  )
}
