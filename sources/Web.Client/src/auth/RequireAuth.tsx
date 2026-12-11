import { Navigate, Outlet, useLocation } from 'react-router'
import { useAuth } from './AuthContext'
import { useDevice } from './useDevice'

/** Nur für angemeldete Mitglieder; mit `allowDevice` reicht auch ein eingerichtetes Eingabegerät (Board-Modus). */
export function RequireAuth({ allowDevice = false }: { allowDevice?: boolean }) {
  const { user, restoring } = useAuth()
  const { device } = useDevice()
  const location = useLocation()

  if (allowDevice && device) return <Outlet />

  if (restoring) {
    return <div className="grid h-full place-items-center text-muted-foreground">Lädt …</div>
  }
  if (!user) {
    return <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />
  }
  return <Outlet />
}
