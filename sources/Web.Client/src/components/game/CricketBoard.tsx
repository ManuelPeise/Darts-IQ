import type { GameStateDto } from '@/api/types'
import { cn } from '@/lib/utils'
import { participantName } from './modes'

const TARGETS = ['20', '19', '18', '17', '16', '15', 'Bull']

function Mark({ count }: { count: number }) {
  // 1 = /, 2 = X, 3 = ⊗ (geschlossen)
  const label = count >= 3 ? 'geschlossen' : `${count} Treffer`
  return (
    <svg viewBox="0 0 24 24" className={cn('mx-auto size-6', count >= 3 ? 'text-success' : 'text-foreground')} role="img" aria-label={label}>
      {count >= 1 && <path d="M6 18L18 6" stroke="currentColor" strokeWidth="2.5" strokeLinecap="round" />}
      {count >= 2 && <path d="M6 6l12 12" stroke="currentColor" strokeWidth="2.5" strokeLinecap="round" />}
      {count >= 3 && <circle cx="12" cy="12" r="10" fill="none" stroke="currentColor" strokeWidth="2.2" />}
    </svg>
  )
}

/** Cricket-Tafel: Ziele als Zeilen, Spieler als Spalten; Punkte und Legs im Kopf. */
export function CricketBoard({ state }: { state: GameStateDto }) {
  const players = state.participants
  const closedByAll = (t: string) => players.every((p) => (p.cricketMarks?.[t] ?? 0) >= 3)

  return (
    <div className="overflow-x-auto rounded-xl bg-surface">
      <table className="w-full border-collapse text-center">
        <thead>
          <tr>
            <th scope="col" className="w-14 p-2"><span className="sr-only">Ziel</span></th>
            {players.map((p) => {
              const active = p.id === state.currentParticipantId && state.status === 'InProgress'
              return (
                <th key={p.id} scope="col" aria-current={active ? 'true' : undefined}
                  className={cn('border-b-2 p-2 align-bottom', active ? 'border-primary' : 'border-border', p.id === state.winnerParticipantId && 'border-success')}>
                  <div className="truncate text-[13px] font-semibold">{participantName(p)}</div>
                  <div className="font-display text-3xl leading-tight font-bold tabular">{p.score ?? 0}</div>
                  <div className="text-xs font-normal text-muted-foreground">Legs {p.legsWon}</div>
                </th>
              )
            })}
          </tr>
        </thead>
        <tbody>
          {TARGETS.map((t) => (
            <tr key={t} className={cn('border-b border-border last:border-0', closedByAll(t) && 'opacity-40')}>
              <th scope="row" className="p-1.5 font-display text-lg font-bold">{t}</th>
              {players.map((p) => (
                <td key={p.id} className="p-1.5"><Mark count={p.cricketMarks?.[t] ?? 0} /></td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
