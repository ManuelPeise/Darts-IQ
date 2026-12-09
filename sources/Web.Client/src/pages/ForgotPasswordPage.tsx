import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { accountApi } from '@/api/account'
import { errorMessage } from '@/api/client'
import { AuthShell } from '@/components/AuthShell'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

export function ForgotPasswordPage() {
  const [email, setEmail] = useState('')
  const [busy, setBusy] = useState(false)
  const [sent, setSent] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function onSubmit(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await accountApi.forgotPassword(email)
      setSent(true)
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  if (sent) {
    return (
      <AuthShell
        title="Schau in dein Postfach"
        subtitle={`Falls ein Konto zu ${email} existiert, haben wir dir einen Link zum Zurücksetzen geschickt. Er ist 60 Minuten gültig.`}
      >
        <Button asChild variant="secondary" size="lg">
          <Link to="/login">Zurück zur Anmeldung</Link>
        </Button>
      </AuthShell>
    )
  }

  return (
    <AuthShell title="Passwort vergessen" subtitle="Gib deine E-Mail-Adresse ein. Wir schicken dir einen Link für ein neues Passwort.">
      <form onSubmit={onSubmit} className="flex flex-col gap-4">
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="email">E-Mail</Label>
          <Input id="email" type="email" autoComplete="email" required value={email} onChange={(e) => setEmail(e.target.value)} />
        </div>
        {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
        <Button type="submit" size="lg" disabled={busy}>
          {busy ? 'Wird gesendet …' : 'Link senden'}
        </Button>
      </form>
      <Link to="/login" className="text-sm font-semibold text-muted-foreground hover:text-foreground">
        Zurück zur Anmeldung
      </Link>
    </AuthShell>
  )
}
