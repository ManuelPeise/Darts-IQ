import { useMutation, useQueryClient } from '@tanstack/react-query'
import type { UserProfileDto } from '@/api/types'

/** Gemeinsam von Profil- und Einstellungsseite genutzt. */
export const PROFILE_KEY = ['profile', 'me']

export function SectionTitle({ children, hint }: { children: string; hint?: string }) {
  return (
    <div>
      <h2 className="heading text-xl">{children}</h2>
      {hint && <p className="text-sm text-muted-foreground">{hint}</p>}
    </div>
  )
}

export function useProfileUpdate<T>(fn: (arg: T) => Promise<UserProfileDto>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: fn,
    onSuccess: (data) => queryClient.setQueryData(PROFILE_KEY, data),
  })
}
