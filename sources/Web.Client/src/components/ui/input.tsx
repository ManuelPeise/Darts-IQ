import type { ComponentProps } from 'react'
import { cn } from '@/lib/utils'

export function Input({ className, ...props }: ComponentProps<'input'>) {
  return (
    <input
      className={cn(
        'h-11 w-full rounded-lg border border-border bg-surface-2 px-3.5 text-[15px] text-foreground placeholder:text-subtle-foreground focus-visible:border-primary focus-visible:outline-none aria-invalid:border-destructive',
        className,
      )}
      {...props}
    />
  )
}
