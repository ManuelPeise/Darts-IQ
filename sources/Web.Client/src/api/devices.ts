import { api } from './client'
import type { DeviceSessionDto, InputDeviceDto, PairingCodeDto, RegisterDeviceResponse } from './types'

export const deviceKeys = {
  all: ['devices'] as const,
  mine: ['devices', 'mine'] as const,
  sessions: ['devices', 'sessions'] as const,
  players: ['devices', 'board', 'players'] as const,
  pairingCode: ['devices', 'board', 'pairing-code'] as const,
}

export const deviceApi = {
  // Mitglied
  register: (name: string) => api<RegisterDeviceResponse>('POST', '/api/Device/Register', { name }),
  mine: () => api<InputDeviceDto[]>('GET', '/api/Device/Mine'),
  rename: (deviceId: number, name: string) => api<InputDeviceDto>('PUT', `/api/Device/Rename/${deviceId}`, { name }),
  block: (deviceId: number) => api<InputDeviceDto>('POST', `/api/Device/Block/${deviceId}`),
  unblock: (deviceId: number) => api<InputDeviceDto>('POST', `/api/Device/Unblock/${deviceId}`),
  remove: (deviceId: number) => api<void>('DELETE', `/api/Device/Delete/${deviceId}`),
  pair: (code: string) => api<DeviceSessionDto>('POST', '/api/Device/Pair', { code }),
  mySessions: () => api<DeviceSessionDto[]>('GET', '/api/Device/MySessions'),
  leave: (deviceId: number) => api<void>('POST', `/api/Device/Leave/${deviceId}`),

  // Gerät (Board-Modus)
  pairingCode: () => api<PairingCodeDto>('POST', '/api/Device/PairingCode'),
  players: () => api<DeviceSessionDto[]>('GET', '/api/Device/Players'),
  endSession: (userId: number) => api<void>('POST', `/api/Device/EndSession/${userId}`),
}
