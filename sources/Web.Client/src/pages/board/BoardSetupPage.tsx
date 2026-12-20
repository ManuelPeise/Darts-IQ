import { useState, type FormEvent } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { useMutation } from '@tanstack/react-query'
import { logout } from '@/api/auth'
import { errorMessage } from '@/api/client'
import { deviceStore } from '@/api/deviceStore'
import { deviceApi } from '@/api/devices'
import { joinBoard } from '@/api/leftBoard'
import { AuthShell } from '@/components/AuthShell'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { SwitchRow } from '@/components/ui/switch-row'

/**
 * Dieses Gerät (Tablet am Board) als Eingabegerät einrichten.
 * Der Besitzer ist angemeldet; danach wird er hier abgemeldet und das Gerät läuft im Board-Modus.
 */
export function BoardSetupPage() {
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const [name, setName] = useState('Board')
  const [joins, setJoins] = useState(params.has('mitspielen'))

  const setup = useMutation({
    mutationFn: async () => {
      const result = await deviceApi.register(name.trim())
      const board = { deviceId: result.deviceId, name: result.name, deviceToken: result.deviceToken }
      // Klappt das Verbinden nicht, ist das Board trotzdem eingerichtet – dann verbindet man sich dort.
      if (joins) await joinBoard(board).catch(() => undefined)
      // Erst das Mitglied abmelden (läuft noch mit dessen Anmeldung), dann in den Board-Modus wechseln.
      await logout()
      deviceStore.setup(board)
    },
    onSuccess: () => navigate('/board', { replace: true }),
  })

  const submit = (e: FormEvent) => {
    e.preventDefault()
    setup.mutate()
  }

  return (
    <AuthShell title="Eingabegerät einrichten" subtitle="Dieses Gerät wird zum Board: Spieler verbinden sich per QR-Code, alle Darts werden hier eingegeben.">
      <form onSubmit={submit} className="flex flex-col gap-4" noValidate>
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="device-name">Name des Geräts</Label>
          <Input id="device-name" required minLength={2} maxLength={50} value={name} onChange={(e) => setName(e.target.value)} />
        </div>
        <SwitchRow id="device-join" label="Ich spiele selbst mit" description="Du bist danach gleich mit dem Board verbunden." checked={joins} onChange={setJoins} />
        <p className="text-sm text-muted-foreground">
          Du wirst auf diesem Gerät abgemeldet. Verwalten (sperren, löschen) kannst du es später in den Einstellungen unter „Eingabegeräte“.
        </p>
        {setup.error && <p role="alert" className="text-sm text-destructive">{errorMessage(setup.error)}</p>}
        <Button type="submit" size="lg" disabled={setup.isPending || name.trim().length < 2}>
          {setup.isPending ? 'Richtet ein …' : 'Als Eingabegerät einrichten'}
        </Button>
        <Button type="button" variant="ghost" onClick={() => navigate(-1)}>Abbrechen</Button>
      </form>
    </AuthShell>
  )
}
