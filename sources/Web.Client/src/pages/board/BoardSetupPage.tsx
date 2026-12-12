import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router'
import { useMutation } from '@tanstack/react-query'
import { logout } from '@/api/auth'
import { errorMessage } from '@/api/client'
import { deviceStore } from '@/api/deviceStore'
import { deviceApi } from '@/api/devices'
import { AuthShell } from '@/components/AuthShell'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

/**
 * Dieses Gerät (Tablet am Board) als Eingabegerät einrichten.
 * Der Besitzer ist angemeldet; danach wird er hier abgemeldet und das Gerät läuft im Board-Modus.
 */
export function BoardSetupPage() {
  const navigate = useNavigate()
  const [name, setName] = useState('Board')

  const setup = useMutation({
    mutationFn: async () => {
      const result = await deviceApi.register(name.trim())
      // Erst das Mitglied abmelden (läuft noch mit dessen Anmeldung), dann in den Board-Modus wechseln.
      await logout()
      deviceStore.setup({ deviceId: result.deviceId, name: result.name, deviceToken: result.deviceToken })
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
