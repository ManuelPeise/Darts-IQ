import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router'
import { CircleCheck, CircleAlert } from 'lucide-react'
import { accountApi } from '@/api/account'
import { errorMessage } from '@/api/client'
import { AuthShell } from '@/components/AuthShell'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

type Status = 'pending' | 'success' | 'failed'

/** Ziel des Links aus der Aktivierungs-E-Mail (/activate?token=…). */
export function ActivatePage() {
  const [params] = useSearchParams()
  const token = params.get('token')
  const [status, setStatus] = useState<Status>(token ? 'pending' : 'failed')
  const [error, setError] = useState<string | null>(token ? null : 'Der Link ist unvollständig.')
  const started = useRef(false)

  useEffect(() => {
    // StrictMode ruft Effekte doppelt auf – der Token darf nur einmal eingelöst werden.
    if (!token || started.current) return
    started.current = true
    accountApi
      .activate(token)
      .then(() => setStatus('success'))
      .catch((err) => {
        setStatus('failed')
        setError(errorMessage(err, 'Der Link ist ungültig oder abgelaufen.'))
      })
  }, [token])

  if (status === 'pending') {
    return <AuthShell title="Konto wird aktiviert …" />
  }

  if (status === 'success') {
    return (
      <AuthShell title="Konto aktiviert" subtitle="Du kannst dich jetzt anmelden.">
        <CircleCheck className="size-12 text-success" aria-hidden="true" />
        <Button asChild size="lg">
          <Link to="/login">Zur Anmeldung</Link>
        </Button>
      </AuthShell>
    )
  }

  return (
    <AuthShell title="Aktivierung fehlgeschlagen" subtitle={error ?? undefined}>
      <CircleAlert className="size-12 text-warning" aria-hidden="true" />
      <ResendActivationForm />
    </AuthShell>
  )
}

/** Fordert einen neuen Aktivierungslink an. Die API antwortet immer gleich (kein Hinweis, ob die Adresse existiert). */
export function ResendActivationForm({ initialEmail = '' }: { initialEmail?: string }) {
  const [email, setEmail] = useState(initialEmail)
  const [busy, setBusy] = useState(false)
  const [sent, setSent] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function onSubmit(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await accountApi.resendActivation(email)
      setSent(true)
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  if (sent) {
    return (
      <p role="status" className="rounded-lg bg-surface p-4 text-muted-foreground">
        Falls ein nicht aktiviertes Konto zu <span className="font-semibold text-foreground">{email}</span> existiert, ist ein neuer Link unterwegs.
      </p>
    )
  }

  return (
    <form onSubmit={onSubmit} className="flex flex-col gap-3">
      <div className="flex flex-col gap-1.5">
        <Label htmlFor="resend-email">Neuen Link an diese E-Mail senden</Label>
        <Input id="resend-email" type="email" autoComplete="email" required value={email} onChange={(e) => setEmail(e.target.value)} />
      </div>
      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
      <Button type="submit" variant="secondary" disabled={busy}>
        {busy ? 'Wird gesendet …' : 'Aktivierungslink senden'}
      </Button>
    </form>
  )
}
