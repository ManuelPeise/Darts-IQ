import { Link } from 'react-router'
import { useQuery } from '@tanstack/react-query'
import { ChevronRight } from 'lucide-react'
import { gameApi } from '@/api/game'
import { useAuth } from '@/auth/AuthContext'
import { MODE_INFO } from '@/components/game/modes'
import { NewGameForm } from '@/components/game/NewGameForm'
import { PageHeader } from '@/components/PageHeader'

export function HomePage() {
  const { user } = useAuth()
  const games = useQuery({ queryKey: ['games'], queryFn: () => gameApi.list(1, 10) })

  return (
    <main className="page grid gap-6 py-5 lg:grid-cols-[minmax(0,1fr)_22rem] lg:items-start lg:py-8 xl:grid-cols-[minmax(0,1fr)_26rem]">
      <div className="flex flex-col gap-4">
        <div>
          <p className="text-sm text-muted-foreground">Hallo {user?.username}</p>
          <PageHeader title="Neues Spiel" />
        </div>
        <NewGameForm />
      </div>

      <section className="flex flex-col gap-3 lg:pt-12">
        <h2 className="font-display text-lg font-bold">Letzte Spiele</h2>
        {games.isLoading && <p className="text-muted-foreground">Lädt …</p>}
        {games.data?.items.length === 0 && <p className="text-muted-foreground">Noch keine Spiele.</p>}
        <ul className="flex flex-col gap-2">
          {games.data?.items.map((g) => (
            <li key={g.gameId}>
              <Link to={`/game/${g.gameId}`} className="flex items-center gap-3 rounded-lg border border-border bg-surface px-4 py-3 hover:bg-surface-2">
                <div className="min-w-0 flex-1">
                  <p className="truncate font-semibold">{g.participants.join(' vs. ')}</p>
                  <p className="text-sm text-muted-foreground">
                    {MODE_INFO[g.mode]?.label ?? g.mode} ·{' '}
                    {g.status === 'Finished' ? `Sieger: ${g.winnerName ?? '–'}` : 'läuft'} ·{' '}
                    {new Date(g.startedAt).toLocaleDateString('de-DE')}
                  </p>
                </div>
                <ChevronRight className="size-5 text-subtle-foreground" aria-hidden="true" />
              </Link>
            </li>
          ))}
        </ul>
      </section>
    </main>
  )
}
