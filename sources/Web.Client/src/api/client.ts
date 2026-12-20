import { deviceStore } from './deviceStore'
import { tokenStore } from './tokenStore'
import type { AuthResponse, ProblemDetails } from './types'

export class ApiError extends Error {
  readonly status: number
  readonly problem?: ProblemDetails

  constructor(status: number, problem?: ProblemDetails) {
    super(problem?.detail ?? problem?.title ?? `Anfrage fehlgeschlagen (${status})`)
    this.status = status
    this.problem = problem
  }
}

let refreshing: Promise<boolean> | null = null

/** Holt mit dem Refresh-Token ein neues Access-Token. Parallele Aufrufe teilen sich eine Anfrage. */
export function refreshSession(): Promise<boolean> {
  const refreshToken = tokenStore.refreshToken
  if (!refreshToken) return Promise.resolve(false)

  refreshing ??= fetch('/api/Auth/Refresh', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ refreshToken }),
  })
    .then(async (res) => {
      if (!res.ok) {
        tokenStore.clear()
        return false
      }
      tokenStore.set((await res.json()) as AuthResponse)
      return true
    })
    .catch(() => false)
    .finally(() => {
      refreshing = null
    })

  return refreshing
}

async function send(method: string, path: string, body?: unknown, retry = true): Promise<Response> {
  // Board-Modus: ein eingerichtetes Eingabegerät meldet sich immer als Gerät an.
  const asDevice = deviceStore.active
  let token = asDevice ? await deviceStore.getAccessToken() : tokenStore.accessToken
  if (!asDevice && !token && tokenStore.refreshToken && (await refreshSession())) {
    token = tokenStore.accessToken
  }

  const isForm = body instanceof FormData
  const headers: Record<string, string> = { Accept: 'application/json' }
  // Bei FormData setzt der Browser Content-Type inkl. Boundary selbst.
  if (body !== undefined && !isForm) headers['Content-Type'] = 'application/json'
  if (token) headers.Authorization = `Bearer ${token}`

  const res = await fetch(path, {
    method,
    headers,
    body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
  })

  if (res.status === 401 && retry && asDevice) {
    deviceStore.invalidate()
    return send(method, path, body, false)
  }
  if (res.status === 401 && retry && !asDevice && tokenStore.refreshToken && (await refreshSession())) {
    return send(method, path, body, false)
  }
  return res
}

async function readJson<T>(res: Response): Promise<T | undefined> {
  if (res.status === 204) return undefined
  const text = await res.text()
  return text ? (JSON.parse(text) as T) : undefined
}

/** Standardaufruf: Erfolg → Body, sonst ApiError mit ProblemDetails. */
export async function api<T>(method: string, path: string, body?: unknown): Promise<T> {
  const res = await send(method, path, body)
  if (!res.ok) {
    throw new ApiError(res.status, await readJson<ProblemDetails>(res).catch(() => undefined))
  }
  return (await readJson<T>(res)) as T
}

/**
 * Aufruf mit einem eigenen Token statt der Anmeldung dieses Browsers (z. B. ein Spieler meldet sich am Board an).
 * Rührt weder die gespeicherte Anmeldung noch den Board-Modus an.
 */
export async function apiAs<T>(token: string | null, method: string, path: string, body?: unknown): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json', 'Content-Type': 'application/json' }
  if (token) headers.Authorization = `Bearer ${token}`
  const res = await fetch(path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) })
  if (!res.ok) throw new ApiError(res.status, await readJson<ProblemDetails>(res).catch(() => undefined))
  return (await readJson<T>(res)) as T
}

/**
 * Für Endpunkte, die auch bei 409/422 einen fachlichen Body liefern (Würfe, Undo, Redo, Bot).
 * Andere Fehler werden als ApiError geworfen.
 */
export async function apiWithStatus<T>(
  method: string,
  path: string,
  body: unknown,
  bodyStatuses: number[],
): Promise<T> {
  const res = await send(method, path, body)
  if (res.ok || bodyStatuses.includes(res.status)) {
    return (await readJson<T>(res)) as T
  }
  throw new ApiError(res.status, await readJson<ProblemDetails>(res).catch(() => undefined))
}

/** Lädt eine Datei mit Anmeldung (z. B. private Profilbilder, die ein <img> ohne Token nicht abrufen kann). */
export async function apiBlob(path: string): Promise<Blob | null> {
  const res = await send('GET', path)
  if (res.status === 404) return null
  if (!res.ok) throw new ApiError(res.status)
  return res.blob()
}

/** Erste lesbare Fehlermeldung aus einem ApiError (Feldfehler oder ProblemDetails). */
export function errorMessage(err: unknown, fallback = 'Etwas ist schiefgelaufen.') {
  if (err instanceof ApiError) {
    const fieldErrors = err.problem?.errors ? Object.values(err.problem.errors).flat() : []
    if (fieldErrors.length) return fieldErrors[0]
    if (err.status === 429) return 'Zu viele Anfragen. Bitte kurz warten.'
    return err.problem?.detail ?? err.problem?.title ?? fallback
  }
  return err instanceof Error ? err.message : fallback
}
