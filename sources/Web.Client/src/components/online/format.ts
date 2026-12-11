import type { CricketSettings, GameMode, X01Settings } from '@/api/types'
import { MODE_INFO } from '@/components/game/modes'

/** Kurzbeschreibung der Einstellungen, z. B. "X01 · 501 · Double Out · First to 3". */
export function describeSettings(mode: GameMode, x01?: X01Settings, cricket?: CricketSettings) {
  const parts = [MODE_INFO[mode].label]
  if (x01) parts.push(String(x01.startScore), x01.outMode === 'Double' ? 'Double Out' : 'Straight Out', `First to ${x01.legsToWin}`)
  if (cricket) parts.push(`First to ${cricket.legsToWin}`)
  return parts.join(' · ')
}

export function minutesLeft(iso: string) {
  return Math.max(0, Math.ceil((Date.parse(iso) - Date.now()) / 60000))
}
