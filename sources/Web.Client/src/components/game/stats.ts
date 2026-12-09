import type { GameStateDto, TurnDto } from '@/api/types'

/** 3-Dart-Average über alle Legs (Bust zählt 0 Punkte, die Darts zählen mit). */
export function threeDartAverage(state: GameStateDto, participantId: number) {
  let points = 0
  let darts = 0
  for (const leg of state.legs) {
    for (const turn of leg.turns) {
      if (turn.participantId !== participantId) continue
      darts += turn.darts.length
      if (!turn.isBust) points += turn.points
    }
  }
  return darts === 0 ? null : (points / darts) * 3
}

export function dartsInLeg(state: GameStateDto, participantId: number) {
  const leg = state.legs.find((l) => l.legNumber === state.currentLegNumber)
  return leg?.turns.filter((t) => t.participantId === participantId).reduce((n, t) => n + t.darts.length, 0) ?? 0
}

/** Offene Aufnahme des Spielers am Zug (0–2 Darts), sonst leer. */
export function openTurn(state: GameStateDto): TurnDto | undefined {
  const leg = state.legs.find((l) => l.legNumber === state.currentLegNumber)
  const last = leg?.turns.at(-1)
  return last && !last.isComplete && last.participantId === state.currentParticipantId ? last : undefined
}

/** Zuletzt abgeschlossene Aufnahme über alle Legs. */
export function lastCompletedTurn(state: GameStateDto): TurnDto | undefined {
  for (let i = state.legs.length - 1; i >= 0; i--) {
    const done = state.legs[i].turns.filter((t) => t.isComplete)
    if (done.length) return done.at(-1)
  }
  return undefined
}

export function formatAverage(value: number | null) {
  return value === null ? '–' : value.toLocaleString('de-DE', { minimumFractionDigits: 1, maximumFractionDigits: 1 })
}
