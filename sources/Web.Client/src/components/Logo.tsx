import { cn } from '@/lib/utils'

/** Dartscheibe als Linienzeichnung in Gold (Ring, Segmentlinien, Bull). */
export function LogoMark({ className }: { className?: string }) {
  const spokes = Array.from({ length: 10 }, (_, i) => (i * Math.PI) / 10)
  return (
    <svg viewBox="0 0 40 40" className={cn('size-9 text-primary', className)} aria-hidden="true">
      <circle cx="20" cy="20" r="18.5" fill="none" stroke="currentColor" strokeWidth="2" />
      <circle cx="20" cy="20" r="14" fill="var(--surface)" stroke="currentColor" strokeWidth="1" opacity="0.9" />
      {spokes.map((a) => (
        <line key={a} x1={20 - 13 * Math.cos(a)} y1={20 - 13 * Math.sin(a)} x2={20 + 13 * Math.cos(a)} y2={20 + 13 * Math.sin(a)}
          stroke="var(--foreground)" strokeWidth="1.1" opacity="0.85" />
      ))}
      <circle cx="20" cy="20" r="3.4" fill="var(--background)" stroke="currentColor" strokeWidth="1.2" />
      <circle cx="20" cy="20" r="1.4" fill="currentColor" />
    </svg>
  )
}

/** Wortmarke: DARTS in Weiß, IQ in Gold. */
export function Wordmark({ className }: { className?: string }) {
  return (
    <span className={cn('heading text-2xl leading-none tracking-[0.04em]', className)}>
      Darts<span className="text-primary">IQ</span>
    </span>
  )
}
