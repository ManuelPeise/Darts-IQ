import type { GameMode, GameStateDto, ParticipantStateDto } from '@/api/types'

export const MODE_INFO: Record<GameMode, { label: string; description: string }> = {
  X01: { label: 'X01', description: '301, 501 oder 701 auf null spielen' },
  Cricket: { label: 'Cricket', description: '20 bis 15 und Bull schließen, Punkte sammeln' },
  AroundTheClock: { label: 'Around the Clock', description: '1 bis 20 der Reihe nach, dann Bull' },
  Bobs27: { label: "Bob's 27", description: 'Doppeltraining: D1 bis Bull, Start mit 27 Punkten' },
  SegmentTraining: { label: 'Segment-Training', description: 'Ein Zielfeld, feste Anzahl Darts' },
}

export const isTrainingMode = (mode: GameMode) => mode === 'AroundTheClock' || mode === 'Bobs27' || mode === 'SegmentTraining'

export function participantName(p: ParticipantStateDto) {
  // Bots mit Profil tragen ihren Namen (z. B. „The Choker“), alte Stufen-Bots „Bot · Stufe n“.
  return p.type === 'Bot' && !p.botKey ? `Bot · Stufe ${p.botLevel}` : p.name
}

export function segmentLabel(segment: number, multiplier: number) {
  if (segment === 25) return multiplier === 2 ? 'Bull' : '25'
  return `${multiplier === 3 ? 'T' : multiplier === 2 ? 'D' : ''}${segment}`
}

/** Endstand: Sieger zuerst, dann je Modus nach Legs, Punkten bzw. Fortschritt. */
export function ranking(state: GameStateDto): ParticipantStateDto[] {
  const score = (p: ParticipantStateDto): number[] => {
    switch (state.mode) {
      case 'X01':
        return [p.legsWon, -(p.remaining ?? 0)]
      case 'Cricket':
        return [p.legsWon, p.score ?? 0]
      case 'AroundTheClock':
        return [p.isFinished ? 1 : 0, p.progress ?? 0]
      case 'Bobs27':
        // Alle 21 Ziele (D1–D20, Bull) geschafft schlägt jeden Punktestand.
        return [(p.progress ?? 0) >= 21 ? 1 : 0, p.score ?? 0, p.progress ?? 0]
      case 'SegmentTraining':
        return [p.score ?? 0, p.hitRate ?? 0]
    }
  }
  return [...state.participants].sort((a, b) => {
    if (a.id === state.winnerParticipantId) return -1
    if (b.id === state.winnerParticipantId) return 1
    const sa = score(a)
    const sb = score(b)
    for (let i = 0; i < sa.length; i++) if (sa[i] !== sb[i]) return sb[i] - sa[i]
    return 0
  })
}
