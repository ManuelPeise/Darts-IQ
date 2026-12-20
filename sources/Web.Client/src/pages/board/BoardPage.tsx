import { useState } from 'react'
import { useNavigate } from 'react-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Download, House, LogOut, Maximize, Minimize, UserRoundX } from 'lucide-react'
import { errorMessage } from '@/api/client'
import { deviceStore } from '@/api/deviceStore'
import { deviceApi, deviceKeys } from '@/api/devices'
import type { GameKind } from '@/api/types'
import { useDevice } from '@/auth/useDevice'
import { useFullscreen } from '@/hooks/useFullscreen'
import { useWakeLock } from '@/hooks/useWakeLock'
import { useInstallPrompt } from '@/lib/pwa'
import { PlayerSignIn } from '@/components/board/PlayerSignIn'
import { QrCode } from '@/components/board/QrCode'
import { CameraCard } from '@/components/camera/CameraCard'
import { NewGameForm } from '@/components/game/NewGameForm'
import { LogoMark, Wordmark } from '@/components/Logo'
import { Avatar } from '@/components/Avatar'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Segmented } from '@/components/ui/segmented'

// Kopplungscodes gelten 90 s – rechtzeitig vorher einen neuen holen.
const CODE_REFRESH_MS = 75_000

/** Board-Modus: QR-Code zum Verbinden, verbundene Spieler und neues Spiel am Gerät. */
export function BoardPage() {
  const { device, rejected } = useDevice()
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const [area, setArea] = useState<GameKind>('Match')
  const [confirmReset, setConfirmReset] = useState(false)
  const fullscreen = useFullscreen()
  const installPrompt = useInstallPrompt()
  // Das Board-Tablet soll nicht in den Standby gehen.
  useWakeLock(!!device && !rejected)

  const players = useQuery({ queryKey: deviceKeys.players, queryFn: deviceApi.players, enabled: !rejected, refetchInterval: 60_000 })
  const code = useQuery({
    queryKey: deviceKeys.pairingCode,
    queryFn: deviceApi.pairingCode,
    enabled: !rejected,
    refetchInterval: CODE_REFRESH_MS,
    refetchIntervalInBackground: true,
  })

  const endSession = useMutation({
    mutationFn: deviceApi.endSession,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: deviceKeys.all }),
  })

  if (!device) return null

  const leave = () => {
    deviceStore.leave()
    navigate('/')
  }

  if (rejected) {
    return (
      <main className="page grid min-h-dvh place-items-center py-8">
        <Card className="flex max-w-md flex-col gap-4 text-center">
          <h1 className="heading text-2xl">Gerät nicht mehr freigegeben</h1>
          <p className="text-muted-foreground">
            „{device.name}“ wurde gesperrt oder gelöscht. Der Besitzer kann es in den Einstellungen wieder entsperren – oder du richtest das Gerät neu ein.
          </p>
          <Button onClick={() => void deviceStore.getAccessToken()}>Erneut prüfen</Button>
          <Button variant="outline" onClick={() => deviceStore.clear()}>Board-Modus beenden</Button>
        </Card>
      </main>
    )
  }

  const isLocalHost = !code.data?.pairUrl && ['localhost', '127.0.0.1', '[::1]'].includes(window.location.hostname)
  const pairUrl = code.data?.pairUrl ?? (code.data ? `${window.location.origin}/pair?code=${encodeURIComponent(code.data.code)}` : null)

  return (
    <main className="page flex min-h-dvh flex-col gap-5 py-5 lg:py-8">
      <header className="flex items-center gap-3">
        <LogoMark className="size-10" />
        <Wordmark className="text-2xl" />
        <span className="ml-2 truncate rounded-sm bg-surface-3 px-2 py-0.5 text-sm font-semibold">{device.name}</span>
        <div className="flex-1" />
        {installPrompt.canInstall && (
          <Button variant="outline" onClick={() => void installPrompt.install()}><Download aria-hidden="true" />Installieren</Button>
        )}
        {fullscreen.supported && (
          <Button variant="ghost" size="icon" aria-label={fullscreen.active ? 'Vollbild beenden' : 'Vollbild'} onClick={fullscreen.toggle}>
            {fullscreen.active ? <Minimize /> : <Maximize />}
          </Button>
        )}
        {!confirmReset && (
          <Button variant="outline" onClick={leave}><House aria-hidden="true" />Zur Web-App</Button>
        )}
        {confirmReset ? (
          <div className="flex items-center gap-2">
            <span className="hidden text-sm text-muted-foreground sm:inline">Board auf diesem Gerät entfernen? Danach müsstest du es neu einrichten.</span>
            <Button variant="outline" onClick={() => setConfirmReset(false)}>Nein</Button>
            <Button variant="primary" onClick={() => deviceStore.clear()}>Entfernen</Button>
          </div>
        ) : (
          <Button variant="ghost" size="icon" aria-label="Board entfernen" onClick={() => setConfirmReset(true)}>
            <LogOut />
          </Button>
        )}
      </header>

      <div className="grid grid-cols-1 gap-5 lg:grid-cols-[22rem_minmax(0,1fr)] lg:items-start xl:grid-cols-[26rem_minmax(0,1fr)]">
        <div className="flex flex-col gap-5">
          <Card className="flex flex-col items-center gap-3 text-center">
            <h2 className="heading text-xl">Mitspielen</h2>
            <p className="text-sm text-muted-foreground">Mit dem Handy scannen und anmelden – deine Darts zählen dann in deine Statistik.</p>
            {pairUrl ? (
              <QrCode value={pairUrl} label="QR-Code zum Verbinden mit diesem Board" className="w-full max-w-64" />
            ) : (
              <div className="aspect-square w-full max-w-64 animate-pulse rounded-lg bg-surface-2" />
            )}
            {pairUrl && <p className="w-full truncate font-mono text-xs text-subtle-foreground" title={pairUrl}>{pairUrl}</p>}
            {isLocalHost && (
              <p role="alert" className="text-sm text-accent-red">
                Das Board ist über „{window.location.hostname}“ geöffnet – ein Handy erreicht diese Adresse nicht.
                Öffne das Board über die Netzwerk-Adresse des Rechners (z. B. http://192.168.x.x:{window.location.port || 80}).
              </p>
            )}
            {code.error && <p role="alert" className="text-sm text-destructive">{errorMessage(code.error)}</p>}
            <PlayerSignIn />
          </Card>

          <Card className="flex flex-col gap-3">
            <h2 className="heading text-xl">Verbunden ({players.data?.length ?? 0})</h2>
            {players.data?.length === 0 && <p className="text-sm text-muted-foreground">Noch niemand verbunden. Gäste kannst du trotzdem direkt eintragen.</p>}
            <ul className="flex flex-col gap-2">
              {players.data?.map((p) => (
                <li key={p.userId} className="flex items-center gap-3 rounded-lg bg-surface-2 p-2 pl-3">
                  <Avatar name={p.displayName || p.username} className="size-9" />
                  <div className="min-w-0 flex-1">
                    <p className="truncate font-semibold">{p.displayName || p.username}</p>
                    {p.displayName && <p className="truncate text-xs text-muted-foreground">@{p.username}</p>}
                  </div>
                  <Button variant="ghost" size="icon" aria-label={`${p.displayName || p.username} abmelden`}
                    onClick={() => endSession.mutate(p.userId)} disabled={endSession.isPending}>
                    <UserRoundX />
                  </Button>
                </li>
              ))}
            </ul>
            <p className="text-xs text-muted-foreground">Verbindungen enden automatisch nach 4 Stunden ohne Spiel.</p>
          </Card>

          <CameraCard enabled={!rejected} />
        </div>

        <div className="flex flex-col gap-4">
          <Segmented label="Bereich" value={area} onChange={setArea} className="self-start"
            options={[{ value: 'Match', label: 'Spielen' }, { value: 'Training', label: 'Training' }]} />
          {players.data && <NewGameForm key={area} area={area} boardPlayers={players.data} />}
          {players.error && <p role="alert" className="text-destructive">{errorMessage(players.error)}</p>}
        </div>
      </div>
    </main>
  )
}
