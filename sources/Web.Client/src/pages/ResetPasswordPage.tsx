import { useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router'
import { accountApi } from '@/api/account'
import { errorMessage } from '@/api/client'
import { AuthShell } from '@/components/AuthShell'
import { PasswordFields, passwordsValid } from '@/components/PasswordFields'
import { Button } from '@/components/ui/button'

/** Ziel des Links aus der E-Mail "Passwort zurücksetzen" (/reset-password?token=…). */
export function ResetPasswordPage() {
  const [params] = useSearchParams()
  const token = params.get('token')
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const [busy, setBusy] = useState(false)
  const [done, setDone] = useState(false)
  const [error, setError] = useState<string | null>(null)

  if (!token) {
    return (
      <AuthShell title="Link unvollständig" subtitle="Bitte öffne den Link aus der E-Mail erneut oder fordere einen neuen an.">
        <Button asChild size="lg"><Link to="/forgot-password">Neuen Link anfordern</Link></Button>
      </AuthShell>
    )
  }

  if (done) {
    return (
      <AuthShell title="Passwort geändert" subtitle="Aus Sicherheitsgründen wurden alle Geräte abgemeldet. Melde dich mit dem neuen Passwort an.">
        <Button asChild size="lg"><Link to="/login">Zur Anmeldung</Link></Button>
      </AuthShell>
    )
  }

  async function onSubmit(e: FormEvent) {
    e.preventDefault()
    if (!passwordsValid(password, confirm)) return
    setBusy(true)
    setError(null)
    try {
      await accountApi.resetPassword(token!, password)
      setDone(true)
    } catch (err) {
      setError(errorMessage(err, 'Der Link ist ungültig oder abgelaufen.'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <AuthShell title="Neues Passwort" subtitle="Wähle ein neues Passwort mit mindestens 8 Zeichen.">
      <form onSubmit={onSubmit} className="flex flex-col gap-4" noValidate>
        <PasswordFields password={password} confirm={confirm} onPasswordChange={setPassword} onConfirmChange={setConfirm} />
        {error && (
          <p role="alert" className="text-sm text-destructive">
            {error}{' '}
            <Link to="/forgot-password" className="font-semibold underline underline-offset-4">Neuen Link anfordern</Link>
          </p>
        )}
        <Button type="submit" size="lg" disabled={busy || !passwordsValid(password, confirm)}>
          {busy ? 'Wird gespeichert …' : 'Passwort speichern'}
        </Button>
      </form>
    </AuthShell>
  )
}
