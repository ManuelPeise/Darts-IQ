import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { register } from '@/api/auth'
import { ApiError } from '@/api/client'
import { AuthShell } from '@/components/AuthShell'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

export function RegisterPage() {
  const [username, setUsername] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [done, setDone] = useState(false)

  async function onSubmit(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    setErrors({})
    try {
      await register({ username, email, password })
      setDone(true)
    } catch (err) {
      if (err instanceof ApiError && err.problem?.errors) {
        // ASP.NET liefert die Feldnamen in PascalCase oder camelCase – vereinheitlichen.
        const normalized: Record<string, string[]> = {}
        for (const [key, value] of Object.entries(err.problem.errors)) normalized[key.toLowerCase()] = value
        setErrors(normalized)
      } else {
        setError(err instanceof Error ? err.message : 'Registrierung fehlgeschlagen.')
      }
    } finally {
      setBusy(false)
    }
  }

  if (done) {
    return (
      <AuthShell title="Fast geschafft" subtitle={`Wir haben dir eine E-Mail an ${email} geschickt. Bestätige den Link darin, dann kannst du dich anmelden.`}>
        <Button asChild size="lg">
          <Link to="/login">Zur Anmeldung</Link>
        </Button>
      </AuthShell>
    )
  }

  const fieldError = (name: string) => errors[name]?.[0]

  return (
    <AuthShell title="Konto erstellen" subtitle="Statistiken, Gegner, Fortschritt – alles an einem Ort.">
      <form onSubmit={onSubmit} className="flex flex-col gap-4" noValidate>
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="username">Benutzername</Label>
          <Input id="username" autoComplete="username" required minLength={3} maxLength={50} value={username} aria-invalid={!!fieldError('username')} onChange={(e) => setUsername(e.target.value)} />
          {fieldError('username') && <p className="text-sm text-destructive">{fieldError('username')}</p>}
        </div>
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="email">E-Mail</Label>
          <Input id="email" type="email" autoComplete="email" required value={email} aria-invalid={!!fieldError('email')} onChange={(e) => setEmail(e.target.value)} />
          {fieldError('email') && <p className="text-sm text-destructive">{fieldError('email')}</p>}
        </div>
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="password">Passwort</Label>
          <Input id="password" type="password" autoComplete="new-password" required minLength={8} value={password} aria-invalid={!!fieldError('password')} onChange={(e) => setPassword(e.target.value)} />
          <p className="text-sm text-subtle-foreground">Mindestens 8 Zeichen.</p>
          {fieldError('password') && <p className="text-sm text-destructive">{fieldError('password')}</p>}
        </div>
        {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
        <Button type="submit" size="lg" disabled={busy} className="mt-2">
          {busy ? 'Wird erstellt …' : 'Registrieren'}
        </Button>
      </form>
      <p className="text-sm text-muted-foreground">
        Schon registriert?{' '}
        <Link to="/login" className="font-semibold text-foreground underline-offset-4 hover:underline">
          Anmelden
        </Link>
      </p>
    </AuthShell>
  )
}
