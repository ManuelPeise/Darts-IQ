import { Dumbbell, Target, type LucideIcon } from 'lucide-react'
import type { GameKind, GameMode } from '@/api/types'

export interface AreaInfo {
  kind: GameKind
  path: string
  label: string
  title: string
  description: string
  icon: LucideIcon
  modes: GameMode[]
}

/**
 * Zwei Bereiche (siehe docs/play-concept.md): Spielen und Training.
 * Jeder gibt seine eigenen Darts ein – Gäste und Bots der Ersteller; Mitspieler mit Konto kommen per Einladung dazu.
 */
export const AREAS: Record<GameKind, AreaInfo> = {
  Match: {
    kind: 'Match',
    path: '/play',
    label: 'Spielen',
    title: 'Spielen',
    description: 'X01, Cricket und Around the Clock – gegen eingeladene Mitspieler, zusammen am Board oder gegen Gäste und Bots.',
    icon: Target,
    modes: ['X01', 'Cricket', 'AroundTheClock'],
  },
  Training: {
    kind: 'Training',
    path: '/training',
    label: 'Training',
    title: 'Training',
    description: 'Gezielt üben: X01 allein, Around the Clock, Bob’s 27 und Segment-Training.',
    icon: Dumbbell,
    modes: ['X01', 'AroundTheClock', 'Bobs27', 'SegmentTraining'],
  },
}

export const AREA_ORDER: GameKind[] = ['Match', 'Training']
