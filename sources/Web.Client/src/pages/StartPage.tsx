import { useAuth } from '@/auth/AuthContext'
import { HomePage } from './HomePage'
import { LandingPage } from './LandingPage'

/** "/": angemeldet die Übersicht, sonst die Landingpage. */
export function StartPage() {
  const { user, restoring } = useAuth()
  if (restoring) return <div className="grid h-full place-items-center text-muted-foreground">Lädt …</div>
  return user ? <HomePage /> : <LandingPage />
}
