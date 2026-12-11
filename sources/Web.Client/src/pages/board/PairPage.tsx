import { useEffect, useRef } from 'react'
import { Link, useSearchParams } from 'react-router'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { CircleCheck } from 'lucide-react'
import { errorMessage } from '@/api/client'
import { deviceApi, deviceKeys } from '@/api/devices'
import { PageHeader } from '@/components/PageHeader'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'

/** Ziel des QR-Codes am Board: das angemeldete Mitglied mit dem Eingabegerät verbinden. */
export function PairPage() {
  const [params] = useSearchParams()
  const code = params.get('code') ?? ''
  const queryClient = useQueryClient()
  const started = useRef(false)

  const pair = useMutation({
    mutationFn: deviceApi.pair,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: deviceKeys.sessions }),
  })
  const leave = useMutation({
    mutationFn: deviceApi.leave,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: deviceKeys.sessions }),
  })

  // Codes gelten nur einmal – auch im StrictMode nur ein Versuch.
  useEffect(() => {
    if (started.current || !code) return
    started.current = true
    pair.mutate(code)
  }, [code, pair])

  return (
    <main className="page flex flex-col gap-5 py-5 lg:py-8">
      <PageHeader title="Mit Board verbinden" />
      <Card className="flex max-w-lg flex-col gap-4">
        {!code && <p className="text-muted-foreground">Kein Code gefunden. Scanne den QR-Code am Board erneut.</p>}
        {pair.isPending && <p className="text-muted-foreground">Verbinde …</p>}
        {pair.error && (
          <>
            <p role="alert" className="text-destructive">{errorMessage(pair.error)}</p>
            <p className="text-sm text-muted-foreground">Der Code ist nur kurz gültig – scanne den aktuellen QR-Code am Board noch einmal.</p>
          </>
        )}
        {pair.data && !leave.isSuccess && (
          <>
            <div className="flex items-center gap-3">
              <CircleCheck className="size-8 shrink-0 text-success" aria-hidden="true" />
              <div>
                <p className="font-semibold">Verbunden mit „{pair.data.deviceName}“</p>
                <p className="text-sm text-muted-foreground">Am Board kannst du jetzt mitspielen. Deine Darts werden dort eingegeben und zählen für deine Statistik.</p>
              </div>
            </div>
            {leave.error && <p role="alert" className="text-sm text-destructive">{errorMessage(leave.error)}</p>}
            <div className="flex flex-wrap gap-2">
              <Button asChild><Link to="/">Fertig</Link></Button>
              <Button variant="outline" onClick={() => leave.mutate(pair.data.deviceId)} disabled={leave.isPending}>Verbindung trennen</Button>
            </div>
          </>
        )}
        {leave.isSuccess && <p className="text-muted-foreground">Verbindung getrennt.</p>}
      </Card>
    </main>
  )
}
