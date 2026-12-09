import { Dumbbell, Globe, Users, type LucideIcon } from 'lucide-react'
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

/** Die drei Bereiche der App – klar getrennt in Navigation, Startseiten und Spielelisten. */
export const AREAS: Record<GameKind, AreaInfo> = {
  Local: {
    kind: 'Local',
    path: '/local',
    label: 'Lokal',
    title: 'Lokal spielen',
    description: 'Alle an einem Gerät – gegen Freunde, Gäste oder Bots.',
    icon: Users,
    modes: ['X01', 'Cricket', 'AroundTheClock'],
  },
  Online: {
    kind: 'Online',
    path: '/online',
    label: 'Online',
    title: 'Online spielen',
    description: 'Jeder an seinem Board und Gerät – Einladungen, Lobby und Freunde.',
    icon: Globe,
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

export const AREA_ORDER: GameKind[] = ['Local', 'Online', 'Training']
