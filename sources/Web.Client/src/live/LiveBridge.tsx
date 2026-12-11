import { useEffect, useRef } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { deviceKeys } from '@/api/devices'
import { onlineKeys } from '@/api/online'
import type { GameStateDto } from '@/api/types'
import { useAuth } from '@/auth/AuthContext'
import { useDevice } from '@/auth/useDevice'
import { live } from './connection'

/**
 * Verbindet die Live-Verbindung mit der Anmeldung und dem Query-Cache:
 * angemeldet → verbinden; GameChanged → Spielstand im Cache ersetzen; OnlineChanged/Wiederverbinden → neu laden.
 */
export function LiveBridge() {
  const { user } = useAuth()
  const { device } = useDevice()
  const queryClient = useQueryClient()
  // Angemeldet ist entweder ein Mitglied oder (Board-Modus) das Eingabegerät.
  const identity = device ? `device-${device.deviceId}` : user ? `user-${user.id}` : null

  const previous = useRef<string | null>(null)

  useEffect(() => {
    const changed = previous.current !== null && previous.current !== identity
    previous.current = identity
    if (!identity) {
      void live.stop()
      return
    }
    // Wechsel Mitglied ↔ Gerät: Verbindung mit der neuen Anmeldung neu aufbauen.
    if (changed) void live.stop().then(() => live.start())
    else void live.start()
  }, [identity])

  useEffect(() => {
    const offGame = live.on('gameChanged', (state) => {
      queryClient.setQueryData<GameStateDto>(['game', state.gameId], (old) =>
        // Ältere Stände (z. B. verspätete Nachricht) nicht über neuere schreiben.
        old && old.version > state.version ? old : state,
      )
    })
    const offOnline = live.on('onlineChanged', () => {
      void queryClient.invalidateQueries({ queryKey: onlineKeys.all })
      void queryClient.invalidateQueries({ queryKey: ['games'] })
    })
    const offReconnected = live.on('reconnected', () => {
      void queryClient.invalidateQueries({ queryKey: onlineKeys.all })
      void queryClient.invalidateQueries({ queryKey: ['game'] })
    })
    const offDevice = live.on('deviceChanged', () => {
      void queryClient.invalidateQueries({ queryKey: deviceKeys.all })
    })
    return () => {
      offGame()
      offOnline()
      offReconnected()
      offDevice()
    }
  }, [queryClient])

  return null
}
