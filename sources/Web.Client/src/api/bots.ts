import { api } from './client'
import type { BotDto } from './types'

export const botKeys = { system: ['bots', 'system'] as const }

export const botApi = {
  system: () => api<BotDto[]>('GET', '/api/Bot/System'),
}

/** Standard-Gegner im Formular (mittlere Stärke). */
export const DEFAULT_BOT_KEY = 'choker'
