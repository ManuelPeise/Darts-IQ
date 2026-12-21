import { useId, useState, type FormEvent, type ReactNode } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { errorMessage } from '@/api/client'
import { deviceKeys, signInPlayer } from '@/api/devices'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

/**
 * Mitspielen ohne QR-Code, z. B. wenn das eigene Handy als Kamera am Stativ steht: einmal am Board anmelden.
 * Danach ist nur der Spieler mit dem Board verbunden; seine Anmeldung bleibt nicht auf dem Gerät.
 */
export function PlayerSignIn({ trigger = 'Ohne Handy anmelden' }: { trigger?: ReactNode }) {
  const id = useId() // kommt auf der Board-Seite zweimal vor
  const queryClient = useQueryClient()
  const [open, setOpen] = useState(false)
  const [name, setName] = useState('')
  const [password, setPassword] = useState('')

  const signIn = useMutation({
    mutationFn: () => signInPlayer({ usernameOrEmail: name.trim(), password }),
    onSuccess: () => {
      close()
      void queryClient.invalidateQueries({ queryKey: deviceKeys.players })
    },
    onError: () => setPassword(''),
  })

  const close = () => {
    setOpen(false)
    setName('')
    setPassword('')
    signIn.reset()
  }

  if (!open) {
    return <Button variant="outline" onClick={() => setOpen(true)}>{trigger}</Button>
  }

  const submit = (e: FormEvent) => {
    e.preventDefault()
    signIn.mutate()
  }

  return (
    <form onSubmit={submit} className="flex w-full flex-col gap-3 text-left" aria-label="Am Board anmelden" autoComplete="off">
      <div className="flex flex-col gap-1.5">
        <Label htmlFor={`${id}-name`}>Benutzername oder E-Mail</Label>
        <Input id={`${id}-name`} required autoFocus autoComplete="off" autoCapitalize="none" value={name} onChange={(e) => setName(e.target.value)} />
      </div>
      <div className="flex flex-col gap-1.5">
        <Label htmlFor={`${id}-password`}>Passwort</Label>
        {/* Gemeinsames Gerät: Der Browser soll das Passwort nicht zum Speichern anbieten. */}
        <Input id={`${id}-password`} type="password" required autoComplete="one-time-code" value={password} onChange={(e) => setPassword(e.target.value)} />
      </div>
      <p className="text-xs text-muted-foreground">Verbindet dich nur mit diesem Board. Deine Anmeldung wird hier nicht gespeichert.</p>
      {signIn.error && <p role="alert" className="text-sm text-destructive">{errorMessage(signIn.error)}</p>}
      <div className="flex gap-2">
        <Button type="submit" disabled={signIn.isPending || !name.trim() || !password}>{signIn.isPending ? 'Verbindet …' : 'Verbinden'}</Button>
        <Button type="button" variant="ghost" onClick={close}>Abbrechen</Button>
      </div>
    </form>
  )
}
