import { BOARD_MM, BOARD_ORDER, labelPosition, ringPath } from '@/lib/dartboard'

/** Dartscheibe in echten Proportionen (mm, Mittelpunkt 0/0) als Inhalt eines SVG. Mit `outline` nur Drähte und Zahlen. */
export function BoardFace({ outline = false }: { outline?: boolean }) {
  const R = BOARD_MM
  const wire = outline ? 'rgba(255,255,255,0.28)' : '#8d8d86'
  return (
    <g stroke={wire} strokeWidth={0.8} pointerEvents="none">
      {!outline && <circle r={196} fill="#101210" stroke="none" />}
      {BOARD_ORDER.map((n, i) => {
        const even = i % 2 === 0
        const single = outline ? 'none' : even ? '#1A1D1A' : '#E9E4D6'
        const ring = outline ? 'none' : even ? '#D9363E' : '#1F9D55'
        const pos = labelPosition(i, 184)
        return (
          <g key={n}>
            <path d={ringPath(i, R.doubleInner, R.doubleOuter)} fill={ring} />
            <path d={ringPath(i, R.tripleOuter, R.doubleInner)} fill={single} />
            <path d={ringPath(i, R.tripleInner, R.tripleOuter)} fill={ring} />
            <path d={ringPath(i, R.outerBull, R.tripleInner)} fill={single} />
            <text x={pos.x} y={pos.y} fill="#E9E4D6" stroke="none" fontSize="17" fontWeight="700" textAnchor="middle"
              dominantBaseline="central" fontFamily="var(--font-display)">{n}</text>
          </g>
        )
      })}
      <circle r={R.outerBull} fill={outline ? 'none' : '#1F9D55'} />
      <circle r={R.bullseye} fill={outline ? 'none' : '#D9363E'} />
    </g>
  )
}
