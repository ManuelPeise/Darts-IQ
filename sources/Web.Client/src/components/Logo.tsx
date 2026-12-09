import { cn } from '@/lib/utils'

export function LogoMark({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 32 32" className={cn('size-8', className)} aria-hidden="true">
      <circle cx="16" cy="16" r="15" fill="var(--surface)" />
      <circle cx="16" cy="16" r="11" fill="none" stroke="var(--primary)" strokeWidth="3" />
      <circle cx="16" cy="16" r="5" fill="var(--success)" />
      <circle cx="16" cy="16" r="2" fill="var(--primary)" />
    </svg>
  )
}
