import type { SensorStatusDto } from '@/api/types'

export type CameraTone = 'ok' | 'busy' | 'off'

/** Kurzer Text und Einfärbung zum Zustand der Kamera. */
export function cameraStatus(s: SensorStatusDto): { tone: CameraTone; text: string } {
  if (!s.isOnline) return { tone: 'off', text: 'Getrennt' }
  switch (s.state) {
    case 'Running':
      return { tone: 'ok', text: 'Erkennt Darts' }
    case 'Ready':
      return { tone: 'busy', text: 'Bereit, Erkennung noch nicht gestartet' }
    case 'Calibrating':
      return { tone: 'busy', text: 'Richtet sich aus – bitte kurz nicht werfen' }
    case 'Paused':
      return { tone: 'busy', text: 'Pausiert' }
    case 'WaitingForEmpty':
      return { tone: 'busy', text: 'Wartet, bis die Scheibe leer ist' }
    case 'Error':
      return { tone: 'off', text: s.problem ?? 'Störung' }
    default:
      return { tone: 'busy', text: 'Startet' }
  }
}

export const TONE_CLASS: Record<CameraTone, string> = { ok: 'text-success', busy: 'text-warning', off: 'text-destructive' }
