import { Link, Navigate, useNavigate } from 'react-router'
import { logout } from '@/api/auth'
import { deviceStore } from '@/api/deviceStore'
import { useAuth } from '@/auth/AuthContext'
import { useDevice } from '@/auth/useDevice'
import { AuthShell } from '@/components/AuthShell'
import { Button } from '@/components/ui/button'

/** /board, während das eingerichtete Board verlassen ist: zurück in den Board-Modus. */
export function BoardResumePage() {
  const { left } = useDevice()
  const { user } = useAuth()
  const navigate = useNavigate()
  if (!left) return <Navigate to={user ? '/board/setup' : '/'} replace />

  const resume = async () => {
    // Am Board soll niemand mit dem Konto eines anderen weiterarbeiten (wie beim Einrichten).
    if (user) await logout()
    deviceStore.resume()
    navigate('/board', { replace: true })
  }

  return (
    <AuthShell title={`Board „${left.name}“`} subtitle="Das Board ist eingerichtet, aber gerade verlassen.">
      <div className="flex flex-col gap-4">
        {user && <p className="text-sm text-muted-foreground">Du wirst dabei auf diesem Gerät abgemeldet.</p>}
        <Button size="lg" onClick={() => void resume()}>Board öffnen</Button>
        <Button asChild variant="ghost"><Link to="/">Zur Startseite</Link></Button>
      </div>
    </AuthShell>
  )
}
