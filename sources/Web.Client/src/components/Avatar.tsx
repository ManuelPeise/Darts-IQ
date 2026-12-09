import { useAuthImage } from '@/hooks/useAuthImage'
import { cn } from '@/lib/utils'

interface AvatarProps {
  name: string
  pictureUrl?: string | null
  className?: string
}

/** Profilbild oder Initialen. */
export function Avatar({ name, pictureUrl, className }: AvatarProps) {
  const src = useAuthImage(pictureUrl)
  const initials = name
    .split(/[\s._-]+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((p) => p[0]!.toUpperCase())
    .join('')

  return (
    <div className={cn('grid size-11 shrink-0 place-items-center overflow-hidden rounded-full bg-surface-3 font-display font-bold text-muted-foreground', className)}>
      {src ? <img src={src} alt="" className="size-full object-cover" /> : <span aria-hidden="true">{initials || '?'}</span>}
    </div>
  )
}
