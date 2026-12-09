import { createContext, useContext, useEffect, useState, type ReactNode } from 'react'
import { refreshSession } from '@/api/client'
import { tokenStore } from '@/api/tokenStore'
import type { UserDto } from '@/api/types'

interface AuthState {
  user: UserDto | null
  /** true, solange beim Start eine gespeicherte Sitzung wiederhergestellt wird. */
  restoring: boolean
}

const AuthContext = createContext<AuthState>({ user: null, restoring: true })

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<UserDto | null>(tokenStore.user)
  const [restoring, setRestoring] = useState(() => !tokenStore.user && !!tokenStore.refreshToken)

  useEffect(() => tokenStore.subscribe(setUser), [])

  useEffect(() => {
    if (!restoring) return
    refreshSession().finally(() => setRestoring(false))
  }, [restoring])

  return <AuthContext.Provider value={{ user, restoring }}>{children}</AuthContext.Provider>
}

export function useAuth() {
  return useContext(AuthContext)
}
