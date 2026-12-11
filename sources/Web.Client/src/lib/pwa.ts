import { useSyncExternalStore } from 'react'

/**
 * PWA: Service Worker registrieren und das Installations-Angebot des Browsers merken
 * (Chrome/Edge/Android: beforeinstallprompt; iOS kennt das nicht – dort „Zum Home-Bildschirm“).
 * Beides funktioniert nur in sicheren Kontexten (HTTPS oder localhost).
 */

interface BeforeInstallPromptEvent extends Event {
  prompt: () => Promise<void>
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>
}

let deferred: BeforeInstallPromptEvent | null = null
const listeners = new Set<() => void>()
const notify = () => listeners.forEach((l) => l())

export function setupPwa() {
  window.addEventListener('beforeinstallprompt', (event) => {
    event.preventDefault() // eigenen Knopf anbieten statt des Browser-Banners
    deferred = event as BeforeInstallPromptEvent
    notify()
  })
  window.addEventListener('appinstalled', () => {
    deferred = null
    notify()
  })

  // Nur im Build – im Vite-Dev-Server würde der Cache die Entwicklung stören.
  if (import.meta.env.PROD && 'serviceWorker' in navigator && window.isSecureContext) {
    window.addEventListener('load', () => {
      navigator.serviceWorker.register('/sw.js').catch(() => undefined)
    })
  }
}

/** Läuft die App bereits installiert (eigenes Fenster ohne Browserleiste)? */
export function isStandalone() {
  return window.matchMedia('(display-mode: standalone)').matches || window.matchMedia('(display-mode: fullscreen)').matches
}

/** Installations-Angebot: `canInstall` und `install()` (zeigt den Dialog des Browsers). */
export function useInstallPrompt() {
  const available = useSyncExternalStore(
    (l) => {
      listeners.add(l)
      return () => listeners.delete(l)
    },
    () => deferred !== null,
  )

  const install = async () => {
    if (!deferred) return
    const event = deferred
    deferred = null
    notify()
    await event.prompt()
    await event.userChoice.catch(() => undefined)
  }

  return { canInstall: available && !isStandalone(), install }
}
