import { api } from './client'
import type { BotDto, BotHistoryDto, BotPersonality, BotStatsDto, StyleAnalysisDto } from './types'

export const botKeys = {
  all: ['bots'] as const,
  system: ['bots', 'system'] as const,
  available: ['bots', 'available'] as const,
  mine: ['bots', 'mine'] as const,
  history: (botId: number) => ['bots', 'history', botId] as const,
  myStyle: ['bots', 'my-style'] as const,
  stats: (botId: number) => ['bots', 'stats', botId] as const,
}

export const botApi = {
  system: () => api<BotDto[]>('GET', '/api/Bot/System'),
  /** Auswahl im Formular: eigene Bots (am Board: die der verbundenen Spieler) und System-Bots. */
  available: () => api<BotDto[]>('GET', '/api/Bot/Available'),
  mine: () => api<BotDto[]>('GET', '/api/Bot/Mine'),
  create: (request: { name: string; baseBotKey: string; personality?: BotPersonality }) => api<BotDto>('POST', '/api/Bot/Create', request),
  update: (botId: number, request: { name: string; personality: BotPersonality }) => api<BotDto>('PUT', `/api/Bot/Update/${botId}`, request),
  remove: (botId: number) => api<void>('DELETE', `/api/Bot/Delete/${botId}`),
  history: (botId: number) => api<BotHistoryDto[]>('GET', `/api/Bot/History/${botId}`),
  myStyle: () => api<StyleAnalysisDto>('GET', '/api/Bot/MyStyle'),
  stats: (botId: number) => api<BotStatsDto>('GET', `/api/Bot/Stats/${botId}`),
  adoptStyle: (botId: number) => api<BotDto>('POST', `/api/Bot/AdoptStyle/${botId}`),
}

/** Standard-Gegner im Formular (mittlere Stärke). */
export const DEFAULT_BOT_KEY = 'choker'

/** Vorlage „Wie ich“ (Profil aus den eigenen X01-Spielen). */
export const STYLE_TEMPLATE_KEY = 'me'

/** Summe der 8 Persönlichkeitswerte eigener Bots (wie BotRules.PersonalityBudget). */
export const PERSONALITY_BUDGET = 440

export const PERSONALITY_TRAITS: { key: keyof BotPersonality; label: string; hint: string }[] = [
  { key: 'consistency', label: 'Konstanz', hint: 'Gleichmäßige Würfe von Aufnahme zu Aufnahme' },
  { key: 'pressureResistance', label: 'Nervenstärke', hint: 'Bleibt bei Leg- und Match-Darts ruhig' },
  { key: 'confidence', label: 'Selbstvertrauen', hint: 'Nach starken Aufnahmen noch sicherer' },
  { key: 'aggression', label: 'Risiko', hint: 'Wählt kurze, riskante Checkout-Wege' },
  { key: 'focus', label: 'Fokus', hint: 'Lässt in langen Legs nicht nach' },
  { key: 'resilience', label: 'Comeback', hint: 'Findet nach schwachen Aufnahmen schnell zurück' },
  { key: 'clutchFactor', label: 'Clutch', hint: 'Wächst in entscheidenden Momenten über sich hinaus' },
  { key: 'adaptability', label: 'Anpassung', hint: 'Stellt sich auf Gegner und Lage ein' },
]

export const personalitySum = (p: BotPersonality) => PERSONALITY_TRAITS.reduce((n, t) => n + p[t.key], 0)

/** Persönlichkeit einer Vorlage anteilig ins Budget kürzen (wie BotLogic.FitIntoBudget). */
export function fitIntoBudget(p: BotPersonality): BotPersonality {
  const sum = personalitySum(p)
  if (sum <= PERSONALITY_BUDGET) return { ...p }
  const f = PERSONALITY_BUDGET / sum
  return Object.fromEntries(PERSONALITY_TRAITS.map((t) => [t.key, Math.floor(p[t.key] * f)])) as unknown as BotPersonality
}
