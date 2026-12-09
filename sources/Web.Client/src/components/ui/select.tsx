import { ChevronDown } from 'lucide-react'
import type { ComponentProps } from 'react'
import { cn } from '@/lib/utils'

/** Natives Select im Stil der Inputs – auf dem Handy mit der System-Auswahl. */
export function Select({ className, children, ...props }: ComponentProps<'select'>) {
  return (
    <div className="relative">
      <select
        className={cn(
          'h-11 w-full appearance-none rounded-lg border border-border bg-surface-2 pr-10 pl-3.5 text-[15px] text-foreground focus-visible:border-primary focus-visible:outline-none',
          className,
        )}
        {...props}
      >
        {children}
      </select>
      <ChevronDown className="pointer-events-none absolute top-1/2 right-3 size-5 -translate-y-1/2 text-subtle-foreground" aria-hidden="true" />
    </div>
  )
}
