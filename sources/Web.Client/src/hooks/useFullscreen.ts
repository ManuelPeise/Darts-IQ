import { useEffect, useState } from 'react'

/** Vollbild über die Fullscreen-API (am iPhone nicht verfügbar → supported = false). */
export function useFullscreen() {
  const supported = typeof document !== 'undefined' && !!document.fullscreenEnabled
  const [active, setActive] = useState(() => !!document.fullscreenElement)

  useEffect(() => {
    const onChange = () => setActive(!!document.fullscreenElement)
    document.addEventListener('fullscreenchange', onChange)
    return () => document.removeEventListener('fullscreenchange', onChange)
  }, [])

  const toggle = () => {
    if (document.fullscreenElement) void document.exitFullscreen().catch(() => undefined)
    else void document.documentElement.requestFullscreen({ navigationUI: 'hide' }).catch(() => undefined)
  }

  return { supported, active, toggle }
}
