import { Link } from 'react-router'
import { useQuery } from '@tanstack/react-query'
import { ChevronRight } from 'lucide-react'
import { gameApi } from '@/api/game'
import type { GameKind } from '@/api/types'
import { cn } from '@/lib/utils'
import { AREAS } from './areas'
import { MODE_INFO } from './modes'

/** "Letzte Spiele" – optional nur eines Bereichs. */
export function RecentGames({ kind, limit = 10, title = 'Letzte Spiele' }: { kind?: GameKind; limit?: number; title?: string }) {
  const games = useQuery({ queryKey: ['games', kind ?? 'all', limit], queryFn: () => gameApi.list(1, limit, kind) })

  return (
    <section className="flex flex-col gap-3">
      <h2 className="font-display text-lg font-bold">{title}</h2>
      {games.isLoading && <p className="text-muted-foreground">Lädt …</p>}
      {games.data?.items.length === 0 && <p className="text-muted-foreground">Noch keine Spiele.</p>}
      <ul className="flex flex-col gap-2">
        {games.data?.items.map((g) => {
          const running = g.status !== 'Finished'
          return (
            <li key={g.gameId}>
              <Link to={`/game/${g.gameId}`} className="flex items-center gap-3 rounded-lg border border-border bg-surface px-4 py-3 hover:bg-surface-2">
                <div className="min-w-0 flex-1">
                  <p className="truncate font-semibold">{g.participants.join(' vs. ')}</p>
                  <p className="text-sm text-muted-foreground">
                    {!kind && `${AREAS[g.kind]?.label ?? g.kind} · `}
                    {MODE_INFO[g.mode]?.label ?? g.mode} ·{' '}
                    {running ? <span className="font-semibold text-warning">läuft</span> : `Sieger: ${g.winnerName ?? '–'}`} ·{' '}
                    {new Date(g.startedAt).toLocaleDateString('de-DE')}
                  </p>
                </div>
                <ChevronRight className={cn('size-5 text-subtle-foreground')} aria-hidden="true" />
              </Link>
            </li>
          )
        })}
      </ul>
    </section>
  )
}
