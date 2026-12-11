import { useEffect } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { onlineKeys } from '@/api/online'
import type { GameStateDto } from '@/api/types'
import { useAuth } from '@/auth/AuthContext'
import { live } from './connection'

/**
 * Verbindet die Live-Verbindung mit der Anmeldung und dem Query-Cache:
 * angemeldet → verbinden; GameChanged → Spielstand im Cache ersetzen; OnlineChanged/Wiederverbinden → neu laden.
 */
export function LiveBridge() {
  const { user } = useAuth()
  const queryClient = useQueryClient()

  useEffect(() => {
    if (!user) {
      void live.stop()
      return
    }
    void live.start()
  }, [user])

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
    return () => {
      offGame()
      offOnline()
      offReconnected()
    }
  }, [queryClient])

  return null
}
