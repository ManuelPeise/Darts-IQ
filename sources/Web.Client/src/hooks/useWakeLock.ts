import { useEffect } from 'react'

/**
 * Hält den Bildschirm wach, solange `active` (z. B. Board-Tablet). Der Browser gibt die Sperre frei,
 * sobald die Seite in den Hintergrund geht – beim Zurückkommen wird sie neu angefordert.
 * Ohne Unterstützung oder ohne sicheren Kontext (HTTPS) passiert einfach nichts.
 */
export function useWakeLock(active: boolean) {
  useEffect(() => {
    if (!active || !('wakeLock' in navigator)) return
    let sentinel: WakeLockSentinel | null = null
    let cancelled = false

    const request = async () => {
      if (document.visibilityState !== 'visible' || sentinel) return
      try {
        sentinel = await navigator.wakeLock.request('screen')
        sentinel.addEventListener('release', () => {
          sentinel = null
        })
        if (cancelled) await sentinel.release()
      } catch {
        // abgelehnt (Akku sparen, kein HTTPS) – nicht weiter schlimm
      }
    }

    void request()
    document.addEventListener('visibilitychange', request)
    return () => {
      cancelled = true
      document.removeEventListener('visibilitychange', request)
      void sentinel?.release().catch(() => undefined)
    }
  }, [active])
}
