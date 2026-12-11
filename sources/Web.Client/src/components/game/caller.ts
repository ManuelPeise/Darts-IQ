import type { GameStateDto, LegDto, ParticipantStateDto, TurnDto } from '@/api/types'

/**
 * Caller (Board-Modus): Was nach einer Zustandsänderung angesagt wird – klassisch auf Englisch.
 * Rein fachlich und ohne Sprachausgabe, damit es testbar bleibt.
 */

/** Höchster Rest, der mit drei Darts noch auscheckbar ist. */
const MAX_CHECKOUT = 170

function completedTurns(state: GameStateDto) {
  return state.legs.reduce((n, leg) => n + leg.turns.filter((t) => t.isComplete).length, 0)
}

function lastCompleted(state: GameStateDto): { leg: LegDto; turn: TurnDto } | undefined {
  for (let i = state.legs.length - 1; i >= 0; i--) {
    const turn = state.legs[i].turns.filter((t) => t.isComplete).at(-1)
    if (turn) return { leg: state.legs[i], turn }
  }
  return undefined
}

function callName(p: ParticipantStateDto | undefined) {
  if (!p) return ''
  return p.type === 'Bot' && !p.botKey ? 'Bot' : p.name
}

function callPoints(turn: TurnDto) {
  if (turn.isBust || turn.points === 0) return 'No score'
  if (turn.points === 180) return 'One hundred and eighty!'
  return String(turn.points)
}

/**
 * Ansagen zwischen zwei Ständen desselben Spiels. Leer, wenn keine Aufnahme neu abgeschlossen wurde
 * (einzelne Darts, Undo/Redo, erneutes Laden).
 */
export function callerLines(prev: GameStateDto | undefined, next: GameStateDto): string[] {
  if (!prev || prev.gameId !== next.gameId || next.version <= prev.version) return []
  if (completedTurns(next) <= completedTurns(prev)) return []

  const done = lastCompleted(next)
  if (!done) return []
  const { leg, turn } = done
  const thrower = next.participants.find((p) => p.id === turn.participantId)
  const lines: string[] = []

  // Leg- bzw. Spielgewinn: „Game shot“ statt Punkten.
  if (next.status === 'Finished' && next.winnerParticipantId !== undefined) {
    const winner = next.participants.find((p) => p.id === next.winnerParticipantId)
    return [`Game shot, and the match! ${callName(winner)}`]
  }
  if (leg.winnerParticipantId !== undefined && leg.winnerParticipantId === turn.participantId) {
    lines.push(`Game shot, and the leg! ${callName(thrower)}`)
  } else if (next.mode === 'X01') {
    lines.push(callPoints(turn))
  }

  // Nächster Spieler – bei X01 mit Rest im Checkout-Bereich „you require …“.
  const current = next.participants.find((p) => p.id === next.currentParticipantId)
  if (current && next.status === 'InProgress') {
    const remaining = current.remaining
    lines.push(
      next.mode === 'X01' && remaining !== undefined && remaining > 1 && remaining <= MAX_CHECKOUT
        ? `${callName(current)}, you require ${remaining}`
        : `${callName(current)} to throw`,
    )
  }
  return lines
}
