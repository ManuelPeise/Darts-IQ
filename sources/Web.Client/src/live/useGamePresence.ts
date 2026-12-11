import { useEffect, useState } from 'react'
import type { PresenceDto } from '@/api/types'
import { live } from './connection'

/** Live-Stand des Spiels abonnieren (über LiveBridge) und Anwesenheit der Spieler mit Konto liefern. */
export function useGamePresence(gameId: number) {
  const [presence, setPresence] = useState<Record<number, PresenceDto>>({})

  useEffect(() => {
    if (!Number.isFinite(gameId)) return
    let active = true
    const load = () =>
      live.joinGame(gameId).then((list) => {
        if (active) setPresence(Object.fromEntries(list.map((p) => [p.userId, p])))
      })
    void load()

    const offPresence = live.on('presenceChanged', (p) => setPresence((old) => (p.userId in old ? { ...old, [p.userId]: p } : old)))
    const offReconnect = live.on('reconnected', () => void load())
    return () => {
      active = false
      offPresence()
      offReconnect()
      void live.leaveGame(gameId)
    }
  }, [gameId])

  return presence
}

/** Sekundengenaue Uhr für Anzeigen wie "getrennt seit 0:42". */
export function useNow(intervalMs = 1000) {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const id = window.setInterval(() => setNow(Date.now()), intervalMs)
    return () => window.clearInterval(id)
  }, [intervalMs])
  return now
}
