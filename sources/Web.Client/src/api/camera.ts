import { api } from './client'
import type { CurrentVisitDto, PairingCodeDto, SensorStatusDto } from './types'

/** Unter „devices“, damit DeviceChanged beides neu lädt (LiveBridge). Der Kopplungscode bewusst nicht: Er soll stehen bleiben. */
export const cameraKeys = {
  status: ['devices', 'board', 'camera'] as const,
  visit: ['devices', 'board', 'visit'] as const,
  pairingCode: ['camera-pairing-code'] as const,
}

type Field = { segment: number; multiplier: number; positionXMm?: number; positionYMm?: number }

export const cameraApi = {
  status: () => api<SensorStatusDto>('GET', '/api/Sensor/Status'),
  pairingCode: () => api<PairingCodeDto>('POST', '/api/Sensor/PairingCode'),
  remove: () => api<void>('DELETE', '/api/Sensor/Remove'),
  /** Hilft der Kamera weiter, wenn sie das Ende des Ziehens nicht erkennt. */
  emptyBoard: () => api<void>('POST', '/api/Sensor/EmptyBoard'),

  setActiveGame: (gameId: number | null) => api<CurrentVisitDto>('POST', '/api/Detection/ActiveGame', { gameId }),
  visit: () => api<CurrentVisitDto>('GET', '/api/Detection/Current'),
  correct: (detectionId: number, field: Field) => api<CurrentVisitDto>('POST', `/api/Detection/Correct/${detectionId}`, field),
  removeDart: (detectionId: number) => api<CurrentVisitDto>('POST', `/api/Detection/Remove/${detectionId}`),
  add: (visitId: number, field: Field, index: number | null) => api<CurrentVisitDto>('POST', `/api/Detection/Add/${visitId}`, { ...field, index }),
  /** „Alles stimmt“: alle Darts der Aufnahme geprüft. */
  confirm: (visitId: number) => api<CurrentVisitDto>('POST', `/api/Detection/Confirm/${visitId}`),
  close: (visitId: number) => api<CurrentVisitDto>('POST', `/api/Detection/Close/${visitId}`),
}
