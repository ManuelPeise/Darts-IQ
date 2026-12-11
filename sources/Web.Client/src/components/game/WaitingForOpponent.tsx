import { Hourglass, Trophy, WifiOff } from 'lucide-react'
import type { ParticipantStateDto, PresenceDto } from '@/api/types'
import { Button } from '@/components/ui/button'
import { useNow } from '@/live/useGamePresence'
import { participantName } from './modes'

/** Muss so lange getrennt sein, bevor der Sieg beansprucht werden kann (wie GameLogic.DisconnectTimeout). */
export const DISCONNECT_TIMEOUT_MS = 5 * 60 * 1000

function duration(ms: number) {
  const s = Math.max(0, Math.floor(ms / 1000))
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`
}

interface Props {
  player: ParticipantStateDto
  presence?: PresenceDto
  canClaim: boolean
  claiming: boolean
  onClaim: () => void
}

/** Anstelle der Eingabe, wenn ein anderer Spieler mit Konto am Zug ist. */
export function WaitingForOpponent({ player, presence, canClaim, claiming, onClaim }: Props) {
  const now = useNow()
  const offlineMs = presence && !presence.isOnline && presence.offlineSince ? now - Date.parse(presence.offlineSince) : null
  const claimReady = canClaim && offlineMs !== null && offlineMs >= DISCONNECT_TIMEOUT_MS

  return (
    <div className="flex flex-1 flex-col items-center justify-center gap-4 rounded-xl bg-surface p-6 text-center" aria-live="polite">
      {offlineMs === null ? (
        <>
          <Hourglass className="size-10 animate-pulse text-muted-foreground" aria-hidden="true" />
          <p className="font-display text-2xl font-bold">{participantName(player)} ist am Zug</p>
          <p className="text-muted-foreground">Die Darts erscheinen hier live.</p>
        </>
      ) : (
        <>
          <WifiOff className="size-10 text-warning" aria-hidden="true" />
          <p className="font-display text-2xl font-bold">{participantName(player)} ist getrennt</p>
          <p className="text-muted-foreground">seit <span className="font-display font-bold text-foreground tabular">{duration(offlineMs)}</span></p>
          {canClaim && !claimReady && (
            <p className="text-sm text-subtle-foreground">Nach 5 Minuten kannst du den Sieg beanspruchen.</p>
          )}
          {claimReady && (
            <Button size="lg" onClick={onClaim} disabled={claiming}><Trophy aria-hidden="true" />Sieg beanspruchen</Button>
          )}
        </>
      )}
    </div>
  )
}
