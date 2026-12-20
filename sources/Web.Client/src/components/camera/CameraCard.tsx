import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Camera } from 'lucide-react'
import { cameraApi, cameraKeys } from '@/api/camera'
import { errorMessage } from '@/api/client'
import { QrCode } from '@/components/board/QrCode'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { cn } from '@/lib/utils'
import { TONE_CLASS, cameraStatus } from './cameraStatus'
import { useCameraStatus } from './useCamera'

// Codes gelten 5 Minuten – rechtzeitig vorher einen neuen holen.
const CODE_REFRESH_MS = 4 * 60_000

/** Board-Seite: Kamera (App DartMetrics-Vision) koppeln, Zustand sehen, entfernen. */
export function CameraCard({ enabled }: { enabled: boolean }) {
  const queryClient = useQueryClient()
  const status = useCameraStatus(enabled)
  const [mode, setMode] = useState<'idle' | 'pairing' | 'removing'>('idle')
  const sensorId = status?.sensorId

  // Neue Kamera gekoppelt: QR-Code schließen.
  useEffect(() => {
    setMode('idle')
  }, [sensorId])

  const remove = useMutation({
    mutationFn: cameraApi.remove,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: cameraKeys.status }),
  })

  if (!status) return null
  const info = status.isPaired ? cameraStatus(status) : null

  return (
    <Card className="flex flex-col gap-3">
      <div className="flex items-center gap-3">
        <h2 className="heading flex-1 text-xl">Kamera</h2>
        <Camera className={cn('size-5', info ? TONE_CLASS[info.tone] : 'text-subtle-foreground')} aria-hidden="true" />
      </div>

      {info ? (
        <div>
          <p className="truncate font-semibold">{status.name}</p>
          <p className={cn('text-sm', TONE_CLASS[info.tone])} role="status">{info.text}</p>
        </div>
      ) : (
        mode !== 'pairing' && <p className="text-sm text-muted-foreground">Mit der App DartMetrics-Vision zählt ein Handy am Stativ deine Darts automatisch.</p>
      )}

      {mode === 'pairing' && <PairingCode />}
      {mode === 'removing' && <p className="text-sm">Kamera wirklich entfernen? Sie muss danach neu gekoppelt werden.</p>}
      {remove.error && <p role="alert" className="text-sm text-destructive">{errorMessage(remove.error)}</p>}

      <div className="flex flex-wrap gap-2">
        {mode === 'idle' && (
          <Button variant={status.isPaired ? 'outline' : 'primary'} onClick={() => setMode('pairing')}>
            {status.isPaired ? 'Andere koppeln' : 'Kamera koppeln'}
          </Button>
        )}
        {mode === 'idle' && status.isPaired && <Button variant="ghost" onClick={() => setMode('removing')}>Entfernen</Button>}
        {mode === 'removing' && <Button disabled={remove.isPending} onClick={() => remove.mutate()}>Ja, entfernen</Button>}
        {mode !== 'idle' && <Button variant="ghost" onClick={() => setMode('idle')}>Abbrechen</Button>}
      </div>
    </Card>
  )
}

function PairingCode() {
  const code = useQuery({
    queryKey: cameraKeys.pairingCode,
    queryFn: cameraApi.pairingCode,
    refetchInterval: CODE_REFRESH_MS,
    // Jedes Öffnen braucht einen frischen Code: Der alte kann eingelöst sein.
    gcTime: 0,
    staleTime: CODE_REFRESH_MS,
  })
  const url = code.data && (code.data.pairUrl ?? `${window.location.origin}/sensor?code=${encodeURIComponent(code.data.code)}`)

  return (
    <div className="flex flex-col items-center gap-3 text-center">
      <p className="text-sm text-muted-foreground">
        In der App DartMetrics-Vision scannen, <strong className="text-foreground">bevor</strong> das Handy ans Stativ kommt.
      </p>
      {url ? (
        <QrCode value={url} label="QR-Code zum Koppeln der Kamera" className="w-full max-w-64" />
      ) : (
        <div className="aspect-square w-full max-w-64 animate-pulse rounded-lg bg-surface-2" />
      )}
      {url && <p className="w-full truncate font-mono text-xs text-subtle-foreground" title={url}>{url}</p>}
      {code.error && <p role="alert" className="text-sm text-destructive">{errorMessage(code.error)}</p>}
    </div>
  )
}
