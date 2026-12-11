import { useEffect, useState } from 'react'
import QRCode from 'qrcode'
import { cn } from '@/lib/utils'

/** QR-Code als Bild (lokal erzeugt, keine externen Dienste). */
export function QrCode({ value, label, className }: { value: string; label: string; className?: string }) {
  const [src, setSrc] = useState<string | null>(null)

  useEffect(() => {
    let active = true
    QRCode.toDataURL(value, { margin: 1, width: 512, errorCorrectionLevel: 'M', color: { dark: '#140d0b', light: '#ffffff' } })
      .then((url) => active && setSrc(url))
      .catch(() => active && setSrc(null))
    return () => {
      active = false
    }
  }, [value])

  return (
    <div className={cn('aspect-square rounded-lg bg-white p-3', className)}>
      {src ? <img src={src} alt={label} className="size-full [image-rendering:pixelated]" /> : <div className="size-full animate-pulse rounded bg-neutral-200" />}
    </div>
  )
}
