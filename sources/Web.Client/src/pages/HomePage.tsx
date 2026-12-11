import { Link } from 'react-router'
import { useQuery } from '@tanstack/react-query'
import { ChevronRight, Mail, Target } from 'lucide-react'
import { onlineApi, onlineKeys } from '@/api/online'
import { useAuth } from '@/auth/AuthContext'
import { AREAS, AREA_ORDER } from '@/components/game/areas'
import { MODE_INFO } from '@/components/game/modes'
import { RecentGames } from '@/components/game/RecentGames'

/** Übersicht: drei klar getrennte Einstiege (Lokal, Online, Training) und die letzten Spiele aller Bereiche. */
export function HomePage() {
  const { user } = useAuth()
  const overview = useQuery({ queryKey: onlineKeys.overview, queryFn: onlineApi.overview })
  const invitations = overview.data?.invitations.length ?? 0
  const myTurn = overview.data?.activeGames.filter((g) => g.isMyTurn) ?? []

  return (
    <main className="page flex flex-col gap-8 py-5 lg:py-8">
      <div>
        <p className="text-muted-foreground">Hallo {user?.username}</p>
        <h1 className="font-display text-3xl font-bold tracking-tight lg:text-4xl">Was spielst du heute?</h1>
      </div>

      {(invitations > 0 || myTurn.length > 0) && (
        <div className="flex flex-col gap-2" aria-live="polite">
          {invitations > 0 && (
            <Link to="/play" className="flex items-center gap-3 rounded-lg border-2 border-primary bg-surface px-4 py-3 hover:bg-surface-2">
              <Mail className="size-5 text-primary" aria-hidden="true" />
              <span className="flex-1 font-semibold">{invitations === 1 ? '1 Einladung wartet' : `${invitations} Einladungen warten`}</span>
              <ChevronRight className="size-5 text-subtle-foreground" aria-hidden="true" />
            </Link>
          )}
          {myTurn.map((g) => (
            <Link key={g.gameId} to={`/game/${g.gameId}`} className="flex items-center gap-3 rounded-lg border-2 border-success bg-surface px-4 py-3 hover:bg-surface-2">
              <Target className="size-5 text-success" aria-hidden="true" />
              <span className="min-w-0 flex-1 truncate"><span className="font-semibold">Du bist am Zug</span> · {g.participants.join(' vs. ')}</span>
              <ChevronRight className="size-5 text-subtle-foreground" aria-hidden="true" />
            </Link>
          ))}
        </div>
      )}

      <div className="grid gap-3 md:grid-cols-2 md:gap-4">
        {AREA_ORDER.map((kind) => {
          const area = AREAS[kind]
          const Icon = area.icon
          return (
            <Link key={kind} to={area.path}
              className="group flex items-center gap-4 rounded-xl border-2 border-border bg-surface p-5 transition-colors hover:border-primary md:flex-col md:items-start md:gap-5 md:p-6">
              <span className="grid size-14 shrink-0 place-items-center rounded-xl bg-surface-3 text-primary [&_svg]:size-7">
                <Icon aria-hidden="true" />
              </span>
              <span className="min-w-0 flex-1">
                <span className="block font-display text-2xl font-bold">{area.label}</span>
                <span className="mt-1 block text-sm text-muted-foreground">{area.description}</span>
                <span className="mt-2 hidden text-xs tracking-[0.06em] text-subtle-foreground uppercase md:block">
                  {area.modes.map((m) => MODE_INFO[m].label).join(' · ')}
                </span>
              </span>
              <ChevronRight className="size-6 shrink-0 text-subtle-foreground transition-transform group-hover:translate-x-1 md:hidden" aria-hidden="true" />
            </Link>
          )
        })}
      </div>

      <div className="lg:max-w-3xl">
        <RecentGames limit={8} />
      </div>
    </main>
  )
}
