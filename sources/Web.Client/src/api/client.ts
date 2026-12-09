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
  let token = tokenStore.accessToken
  if (!token && tokenStore.refreshToken && (await refreshSession())) {
    token = tokenStore.accessToken
  }

  const headers: Record<string, string> = { Accept: 'application/json' }
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  if (token) headers.Authorization = `Bearer ${token}`

  const res = await fetch(path, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
  })

  if (res.status === 401 && retry && tokenStore.refreshToken && (await refreshSession())) {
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
