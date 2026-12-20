import { logout } from './auth'
import { apiAs, refreshSession } from './client'
import { deviceStore, type StoredDevice } from './deviceStore'
import { deviceKeys } from './devices'
import { tokenStore } from './tokenStore'
import type { CreateGameRequest, DeviceAuthResponse, DeviceSessionDto, GameStateDto, PairingCodeDto, SensorStatusDto } from './types'

/**
 * Das Board dieses Browsers, während man in der normalen Web-App ist. So lässt sich ein Kamera-Spiel mit dem eigenen
 * Konto starten: Die Kamera gehört zum Board, also legt das Board das Spiel an und übernimmt danach den Bildschirm.
 */

export const leftBoardKeys = {
  camera: (deviceId: number) => [...deviceKeys.all, 'left-board', deviceId, 'camera'] as const,
}

let cached: { deviceToken: string; accessToken: string; expiresAt: number } | null = null

async function boardToken(board: StoredDevice): Promise<string> {
  if (cached?.deviceToken === board.deviceToken && Date.now() < cached.expiresAt - 30_000) return cached.accessToken
  const auth = await apiAs<DeviceAuthResponse>(null, 'POST', '/api/Device/Token', { deviceToken: board.deviceToken })
  cached = { deviceToken: board.deviceToken, accessToken: auth.accessToken, expiresAt: Date.parse(auth.accessTokenExpiresAt) }
  return auth.accessToken
}

export async function leftBoardCamera(board: StoredDevice): Promise<SensorStatusDto> {
  return apiAs<SensorStatusDto>(await boardToken(board), 'GET', '/api/Sensor/Status')
}

/** Angemeldeten Spieler mit einem Board dieses Browsers verbinden. */
export async function joinBoard(board: StoredDevice): Promise<void> {
  if (!tokenStore.accessToken) await refreshSession()
  const { code } = await apiAs<PairingCodeDto>(await boardToken(board), 'POST', '/api/Device/PairingCode')
  await apiAs<DeviceSessionDto>(tokenStore.accessToken, 'POST', '/api/Device/Pair', { code })
}

/** Zusammen am Board spielen: sich selbst verbinden, hier abmelden und in den Board-Modus wechseln. */
export async function openLeftBoardWithMe(board: StoredDevice): Promise<void> {
  await joinBoard(board)
  await logout()
  deviceStore.resume()
}

/** Angemeldeten Spieler mit dem Board verbinden, Spiel dort anlegen und in den Board-Modus wechseln. */
export async function startGameOnLeftBoard(board: StoredDevice, request: CreateGameRequest): Promise<void> {
  await joinBoard(board)
  const game = await apiAs<GameStateDto>(await boardToken(board), 'POST', '/api/Game/Create', request)
  deviceStore.resumeAt(`/game/${game.gameId}`)
}
