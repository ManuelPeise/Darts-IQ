import { useEffect, useState } from 'react'
import { apiBlob } from '@/api/client'

/**
 * Lädt ein Bild der API mit Token und liefert eine Object-URL.
 * Nötig, weil <img src> keinen Authorization-Header mitsendet (private Profilbilder).
 */
export function useAuthImage(path: string | undefined | null) {
  const [url, setUrl] = useState<string | null>(null)

  useEffect(() => {
    if (!path) {
      setUrl(null)
      return
    }
    let objectUrl: string | null = null
    let cancelled = false
    apiBlob(path)
      .then((blob) => {
        if (cancelled || !blob) return
        objectUrl = URL.createObjectURL(blob)
        setUrl(objectUrl)
      })
      .catch(() => !cancelled && setUrl(null))
    return () => {
      cancelled = true
      if (objectUrl) URL.revokeObjectURL(objectUrl)
    }
  }, [path])

  return url
}
