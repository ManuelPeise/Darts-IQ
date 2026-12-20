import type { DeviceAuthResponse } from './types'

/**
 * Board-Modus: Dieses Gerät ist als Eingabegerät registriert.
 * Das Geräte-Token liegt in localStorage (übersteht Neustarts), das kurzlebige Zugangstoken nur im Speicher.
 * Ist ein Gerät eingerichtet, laufen alle API-Aufrufe und die Live-Verbindung mit der Geräte-Anmeldung.
 */
const KEY = 'darts-iq.device'
/** Gesetzt, solange der Board-Modus verlassen, das Gerät aber noch eingerichtet ist. */
const LEFT_KEY = 'darts-iq.device-left'

export interface StoredDevice {
  deviceId: number
  name: string
  deviceToken: string
}

export interface DeviceState {
  device: StoredDevice | null
  /** Eingerichtetes Board, das gerade verlassen ist (normale Web-App); zurück mit resume(). */
  left: StoredDevice | null
  /** true, wenn die API das Geräte-Token abgelehnt hat (gesperrt oder gelöscht). */
  rejected: boolean
}

type Listener = () => void

function read(): StoredDevice | null {
  try {
    const raw = localStorage.getItem(KEY)
    return raw ? (JSON.parse(raw) as StoredDevice) : null
  } catch {
    return null
  }
}

function write(device: StoredDevice | null) {
  try {
    if (device) localStorage.setItem(KEY, JSON.stringify(device))
    else localStorage.removeItem(KEY)
  } catch {
    // Speicher nicht verfügbar – das Gerät gilt dann nur bis zum Reload.
  }
}

function readLeft() {
  try {
    return localStorage.getItem(LEFT_KEY) === '1'
  } catch {
    return false
  }
}

function writeLeft(left: boolean) {
  try {
    if (left) localStorage.setItem(LEFT_KEY, '1')
    else localStorage.removeItem(LEFT_KEY)
  } catch {
    // Speicher nicht verfügbar – gilt nur bis zum Reload.
  }
}

const stored = read()
let state: DeviceState = readLeft() ? { device: null, left: stored, rejected: false } : { device: stored, left: null, rejected: false }
let accessToken: string | null = null
let accessTokenExpiresAt = 0
let pending: Promise<string | null> | null = null
const listeners = new Set<Listener>()

function update(next: Partial<DeviceState>) {
  state = { ...state, ...next }
  listeners.forEach((l) => l())
}

export const deviceStore = {
  get state() {
    return state
  },
  get active() {
    return state.device !== null
  },

  /** Nach der Registrierung: Gerät dauerhaft merken. */
  setup(device: StoredDevice) {
    accessToken = null
    accessTokenExpiresAt = 0
    write(device)
    writeLeft(false)
    update({ device, left: null, rejected: false })
  },

  /** Zur normalen Web-App wechseln; das Board bleibt eingerichtet. */
  leave() {
    if (!state.device) return
    accessToken = null
    accessTokenExpiresAt = 0
    writeLeft(true)
    update({ device: null, left: state.device, rejected: false })
  },

  /** Zurück in den Board-Modus. */
  resume() {
    if (!state.left) return
    writeLeft(false)
    update({ device: state.left, left: null, rejected: false })
  },

  /** Wie resume(), aber direkt auf einer Seite des Board-Modus. Neu laden, weil der Wechsel sonst auf /board umleitet. */
  resumeAt(path: string) {
    if (!state.left) return
    writeLeft(false)
    window.location.assign(path)
  },

  /** Board-Modus auf diesem Gerät beenden (Token vergessen). */
  clear() {
    accessToken = null
    accessTokenExpiresAt = 0
    write(null)
    writeLeft(false)
    update({ device: null, left: null, rejected: false })
  },

  /** Zugangstoken verwerfen (z. B. nach 401), beim nächsten Aufruf wird ein neues geholt. */
  invalidate() {
    accessToken = null
    accessTokenExpiresAt = 0
  },

  /** Gültiges Zugangstoken; tauscht bei Bedarf das Geräte-Token. Parallele Aufrufe teilen sich eine Anfrage. */
  getAccessToken(): Promise<string | null> {
    const device = state.device
    if (!device) return Promise.resolve(null)
    if (accessToken && Date.now() < accessTokenExpiresAt - 30_000) return Promise.resolve(accessToken)

    pending ??= fetch('/api/Device/Token', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ deviceToken: device.deviceToken }),
    })
      .then(async (res) => {
        if (state.device?.deviceToken !== device.deviceToken) return null // Board inzwischen verlassen
        if (res.status === 401) {
          update({ rejected: true })
          return null
        }
        if (!res.ok) return null
        const auth = (await res.json()) as DeviceAuthResponse
        if (state.device?.deviceToken !== device.deviceToken) return null
        accessToken = auth.accessToken
        accessTokenExpiresAt = Date.parse(auth.accessTokenExpiresAt)
        if (state.rejected || auth.name !== device.name) {
          const renamed = { ...device, name: auth.name }
          write(renamed)
          update({ device: renamed, rejected: false })
        }
        return accessToken
      })
      .catch(() => null)
      .finally(() => {
        pending = null
      })
    return pending
  },

  subscribe(listener: Listener) {
    listeners.add(listener)
    return () => {
      listeners.delete(listener)
    }
  },
}
