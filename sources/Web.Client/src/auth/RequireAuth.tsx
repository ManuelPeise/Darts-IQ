import { Navigate, Outlet, useLocation } from 'react-router'
import { useAuth } from './AuthContext'

export function RequireAuth() {
  const { user, restoring } = useAuth()
  const location = useLocation()

  if (restoring) {
    return <div className="grid h-full place-items-center text-muted-foreground">Lädt …</div>
  }
  if (!user) {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />
  }
  return <Outlet />
}
