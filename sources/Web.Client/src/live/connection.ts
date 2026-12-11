import {
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
  type HubConnection,
} from '@microsoft/signalr'
import { refreshSession } from '@/api/client'
import { deviceStore } from '@/api/deviceStore'
import { tokenStore } from '@/api/tokenStore'
import type { GameStateDto, PresenceDto } from '@/api/types'

/**
 * Eine gemeinsame SignalR-Verbindung zu /hubs/game.
 * Würfe laufen weiter per REST – der Hub liefert nur Änderungen (GameChanged, OnlineChanged, PresenceChanged).
 * Nach einem Wiederverbinden werden geöffnete Spiele erneut betreten und "reconnected" gemeldet (Stand nachladen).
 */

export type LiveStatus = 'disconnected' | 'connecting' | 'connected' | 'reconnecting'

type Handlers = {
  gameChanged: (state: GameStateDto) => void
  onlineChanged: (event: { matchId?: number; gameId?: number }) => void
  presenceChanged: (presence: PresenceDto) => void
  /** Board-Modus: Spieler haben sich am Gerät an- oder abgemeldet. */
  deviceChanged: () => void
  reconnected: () => void
  status: (status: LiveStatus) => void
}

const listeners: { [K in keyof Handlers]: Set<Handlers[K]> } = {
  gameChanged: new Set(),
  onlineChanged: new Set(),
  presenceChanged: new Set(),
  deviceChanged: new Set(),
  reconnected: new Set(),
  status: new Set(),
}

let connection: HubConnection | null = null
let starting: Promise<void> | null = null
let status: LiveStatus = 'disconnected'
const openGames = new Map<number, number>() // gameId → Anzahl offener Ansichten

function setStatus(next: LiveStatus) {
  status = next
  listeners.status.forEach((l) => l(next))
}

function emit<K extends keyof Handlers>(event: K, ...args: Parameters<Handlers[K]>) {
  listeners[event].forEach((l) => (l as (...a: Parameters<Handlers[K]>) => void)(...args))
}

async function accessToken() {
  if (deviceStore.active) return (await deviceStore.getAccessToken()) ?? ''
  if (!tokenStore.accessToken) await refreshSession()
  return tokenStore.accessToken ?? ''
}

function build() {
  const c = new HubConnectionBuilder()
    .withUrl('/hubs/game', { accessTokenFactory: accessToken })
    // 0, 2, 5, 10, 20 s, danach alle 30 s – nie endgültig aufgeben (Handy im Standby, WLAN-Wechsel).
    .withAutomaticReconnect({ nextRetryDelayInMilliseconds: (ctx) => [0, 2000, 5000, 10000, 20000][ctx.previousRetryCount] ?? 30000 })
    .configureLogging(LogLevel.Warning)
    .build()

  c.on('GameChanged', (state: GameStateDto) => emit('gameChanged', state))
  c.on('OnlineChanged', (event: { matchId?: number; gameId?: number }) => emit('onlineChanged', event ?? {}))
  c.on('PresenceChanged', (presence: PresenceDto) => emit('presenceChanged', presence))
  c.on('DeviceChanged', () => emit('deviceChanged'))

  c.onreconnecting(() => setStatus('reconnecting'))
  c.onreconnected(async () => {
    setStatus('connected')
    await Promise.all([...openGames.keys()].map((id) => c.invoke('JoinGame', id).catch(() => undefined)))
    emit('reconnected')
  })
  c.onclose(() => setStatus('disconnected'))
  return c
}

export const live = {
  get status() {
    return status
  },

  /** Verbindung aufbauen (nach dem Anmelden). Mehrfache Aufrufe sind unschädlich. */
  async start() {
    if (connection?.state === HubConnectionState.Connected) return
    if (starting) return starting
    connection ??= build()
    setStatus('connecting')
    starting = connection
      .start()
      .then(() => setStatus('connected'))
      .catch(() => {
        setStatus('disconnected')
        // Erneut versuchen – z. B. API startet noch.
        window.setTimeout(() => void live.start(), 5000)
      })
      .finally(() => {
        starting = null
      })
    return starting
  },

  /** Verbindung beenden (beim Abmelden). */
  async stop() {
    openGames.clear()
    const c = connection
    connection = null
    if (c) await c.stop().catch(() => undefined)
    setStatus('disconnected')
  },

  /** Spiel öffnen: Live-Stand empfangen. Liefert die Anwesenheit der Spieler mit Konto. */
  async joinGame(gameId: number): Promise<PresenceDto[]> {
    openGames.set(gameId, (openGames.get(gameId) ?? 0) + 1)
    await live.start()
    if (connection?.state !== HubConnectionState.Connected) return []
    return connection.invoke<PresenceDto[]>('JoinGame', gameId).catch(() => [])
  },

  async leaveGame(gameId: number) {
    const n = (openGames.get(gameId) ?? 1) - 1
    if (n > 0) {
      openGames.set(gameId, n)
      return
    }
    openGames.delete(gameId)
    if (connection?.state === HubConnectionState.Connected) await connection.invoke('LeaveGame', gameId).catch(() => undefined)
  },

  on<K extends keyof Handlers>(event: K, handler: Handlers[K]) {
    listeners[event].add(handler)
    return () => {
      listeners[event].delete(handler)
    }
  },
}
