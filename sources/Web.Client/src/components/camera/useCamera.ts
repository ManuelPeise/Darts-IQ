import { useEffect } from 'react'
import { useQuery } from '@tanstack/react-query'
import { cameraApi, cameraKeys } from '@/api/camera'
import { live } from '@/live/connection'

/** Kamera des Boards. Regelmäßig nachladen: Dass sie sich nicht mehr meldet, löst kein Ereignis aus. */
export function useCameraStatus(enabled: boolean) {
  return useQuery({ queryKey: cameraKeys.status, queryFn: cameraApi.status, enabled, refetchInterval: 10_000 }).data
}

// Nacheinander senden, sonst könnte beim schnellen Wechsel „kein Spiel“ nach dem neuen Spiel ankommen.
let queue: Promise<unknown> = Promise.resolve()
function announce(gameId: number | null) {
  queue = queue.then(() => cameraApi.setActiveGame(gameId)).catch(() => undefined)
}

/** Laufende Aufnahme der Kamera. Meldet dem Server, dass dieses Spiel am Board geöffnet ist. */
export function useCameraVisit(gameId: number, enabled: boolean, isPaired: boolean) {
  useEffect(() => {
    if (!enabled) return
    announce(gameId)
    // War der Server beim Öffnen nicht erreichbar, holt das Wiederverbinden es nach.
    const off = live.on('reconnected', () => announce(gameId))
    return () => {
      off()
      announce(null)
    }
  }, [enabled, gameId])

  return useQuery({
    queryKey: cameraKeys.visit,
    queryFn: cameraApi.visit,
    enabled: enabled && isPaired,
    // Normalfall ist DeviceChanged; das hier fängt verlorene Meldungen ab.
    refetchInterval: 5_000,
  }).data
}
