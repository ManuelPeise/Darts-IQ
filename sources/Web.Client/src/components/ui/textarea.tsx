import type { ComponentProps } from 'react'
import { cn } from '@/lib/utils'

export function Textarea({ className, ...props }: ComponentProps<'textarea'>) {
  return (
    <textarea
      className={cn(
        'min-h-24 w-full resize-y rounded-lg border border-border bg-surface-2 px-3.5 py-2.5 text-[15px] text-foreground placeholder:text-subtle-foreground focus-visible:border-primary focus-visible:outline-none',
        className,
      )}
      {...props}
    />
  )
}
