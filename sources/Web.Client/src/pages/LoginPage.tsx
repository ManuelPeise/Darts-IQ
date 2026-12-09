import { useState, type FormEvent } from 'react'
import { Link, Navigate, useLocation, useNavigate } from 'react-router'
import { login } from '@/api/auth'
import { ApiError } from '@/api/client'
import { useAuth } from '@/auth/AuthContext'
import { AuthShell } from '@/components/AuthShell'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

export function LoginPage() {
  const { user } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const from = (location.state as { from?: string } | null)?.from ?? '/'

  const [usernameOrEmail, setUsernameOrEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  if (user) return <Navigate to={from} replace />

  async function onSubmit(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await login({ usernameOrEmail, password })
      navigate(from, { replace: true })
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) setError('Benutzername oder Passwort ist falsch.')
      else if (err instanceof ApiError && err.status === 403) setError('Das Konto ist noch nicht aktiviert oder gesperrt.')
      else if (err instanceof ApiError && err.status === 429) setError('Zu viele Versuche. Bitte kurz warten.')
      else setError(err instanceof Error ? err.message : 'Anmeldung fehlgeschlagen.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <AuthShell title="Anmelden" subtitle="Willkommen zurück am Oche.">
      <form onSubmit={onSubmit} className="flex flex-col gap-4">
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="user">Benutzername oder E-Mail</Label>
          <Input id="user" autoComplete="username" required value={usernameOrEmail} onChange={(e) => setUsernameOrEmail(e.target.value)} />
        </div>
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="password">Passwort</Label>
          <Input id="password" type="password" autoComplete="current-password" required value={password} onChange={(e) => setPassword(e.target.value)} />
        </div>
        {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
        <Button type="submit" size="lg" disabled={busy} className="mt-2">
          {busy ? 'Anmelden …' : 'Anmelden'}
        </Button>
      </form>
      <p className="text-sm text-muted-foreground">
        Noch kein Konto?{' '}
        <Link to="/register" className="font-semibold text-foreground underline-offset-4 hover:underline">
          Registrieren
        </Link>
      </p>
    </AuthShell>
  )
}
