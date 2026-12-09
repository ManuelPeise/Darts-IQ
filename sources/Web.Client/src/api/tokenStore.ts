import type { AuthResponse, UserDto } from './types'

// Access-Token nur im Speicher; Refresh-Token in localStorage, damit ein Reload eingeloggt bleibt.
// Später ggf. auf ein HttpOnly-Cookie umstellen (braucht API-Änderung).
const REFRESH_KEY = 'darts-iq.refreshToken'

type Listener = (user: UserDto | null) => void

let accessToken: string | null = null
let accessTokenExpiresAt = 0
let currentUser: UserDto | null = null
const listeners = new Set<Listener>()

function readRefresh(): string | null {
  try {
    return localStorage.getItem(REFRESH_KEY)
  } catch {
    return null
  }
}

function writeRefresh(value: string | null) {
  try {
    if (value) localStorage.setItem(REFRESH_KEY, value)
    else localStorage.removeItem(REFRESH_KEY)
  } catch {
    // Speicher nicht verfügbar (z. B. privater Modus) – dann gilt die Sitzung nur bis zum Reload.
  }
}

export const tokenStore = {
  get accessToken() {
    // 30 s Puffer, damit ein Token nicht auf dem Weg zur API abläuft.
    return accessToken && Date.now() < accessTokenExpiresAt - 30_000 ? accessToken : null
  },
  get refreshToken() {
    return readRefresh()
  },
  get user() {
    return currentUser
  },
  set(auth: AuthResponse) {
    accessToken = auth.accessToken
    accessTokenExpiresAt = Date.parse(auth.accessTokenExpiresAt)
    currentUser = auth.user
    writeRefresh(auth.refreshToken)
    listeners.forEach((l) => l(currentUser))
  },
  clear() {
    accessToken = null
    accessTokenExpiresAt = 0
    currentUser = null
    writeRefresh(null)
    listeners.forEach((l) => l(null))
  },
  subscribe(listener: Listener) {
    listeners.add(listener)
    return () => {
      listeners.delete(listener)
    }
  },
}
