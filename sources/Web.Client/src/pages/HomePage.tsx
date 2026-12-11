import { Link } from 'react-router'
import { useQuery } from '@tanstack/react-query'
import { Bot, ChartLine, ChevronRight, Dumbbell, Mail, Target, Users, type LucideIcon } from 'lucide-react'
import { onlineApi, onlineKeys } from '@/api/online'
import { profileApi } from '@/api/profile'
import { useAuth } from '@/auth/AuthContext'
import { RecentGames } from '@/components/game/RecentGames'
import { cn } from '@/lib/utils'

interface Entry {
  to: string
  title: string
  text: string
  cta: string
  icon: LucideIcon
  tone: 'gold' | 'red' | 'green'
}

const ENTRIES: Entry[] = [
  { to: '/training', title: 'Training', text: 'X01 allein, Around the Clock, Bob’s 27 oder Segment – jeder Dart wird erfasst.', cta: 'Training starten', icon: Dumbbell, tone: 'gold' },
  { to: '/play?gegner=geraet', title: 'Gegen Bot spielen', text: '301, 501 oder Cricket gegen einen Bot oder Gäste auf deinem Gerät.', cta: 'Gegner wählen', icon: Bot, tone: 'red' },
  { to: '/play', title: 'Mit Mitspielern', text: 'Einladen oder in die Lobby – jeder gibt seine Darts auf seinem Handy ein, live für alle.', cta: 'Match starten', icon: Users, tone: 'gold' },
  { to: '/statistics', title: 'Statistiken', text: 'Averages, Doppelquoten, Heatmap und deine Entwicklung über die Zeit.', cta: 'Ansehen', icon: ChartLine, tone: 'green' },
]

const TONE: Record<Entry['tone'], string> = {
  gold: 'bg-primary/15 text-primary',
  red: 'bg-accent-red/20 text-accent-red',
  green: 'bg-success/15 text-success',
}

/** Startseite nach dem Anmelden: Begrüßung, Hinweise (Einladungen, am Zug) und Einstiege. */
export function HomePage() {
  const { user } = useAuth()
  const profile = useQuery({ queryKey: ['profile', 'me'], queryFn: profileApi.me })
  const overview = useQuery({ queryKey: onlineKeys.overview, queryFn: onlineApi.overview })
  const invitations = overview.data?.invitations.length ?? 0
  const myTurn = overview.data?.activeGames.filter((g) => g.isMyTurn) ?? []
  const name = profile.data?.displayName ?? user?.username ?? ''
  const today = new Date().toLocaleDateString('de-DE', { weekday: 'long', day: 'numeric', month: 'long' })

  return (
    <main className="page flex max-w-6xl flex-col gap-8 py-6 lg:py-10">
      <div>
        <p className="eyebrow">{today}</p>
        <h1 className="heading mt-2 text-5xl lg:text-6xl">Hallo, {name}</h1>
        <p className="mt-2 text-lg text-muted-foreground">Trainiere gezielt oder fordere jemanden heraus.</p>
      </div>

      {(invitations > 0 || myTurn.length > 0) && (
        <div className="flex flex-col gap-2" aria-live="polite">
          {invitations > 0 && (
            <Link to="/play" className="flex items-center gap-3 rounded-xl border border-primary bg-surface px-4 py-3 hover:bg-surface-2">
              <Mail className="size-5 text-primary" aria-hidden="true" />
              <span className="flex-1 font-semibold">{invitations === 1 ? '1 Einladung wartet' : `${invitations} Einladungen warten`}</span>
              <ChevronRight className="size-5 text-subtle-foreground" aria-hidden="true" />
            </Link>
          )}
          {myTurn.map((g) => (
            <Link key={g.gameId} to={`/game/${g.gameId}`} className="flex items-center gap-3 rounded-xl border border-success bg-surface px-4 py-3 hover:bg-surface-2">
              <Target className="size-5 text-success" aria-hidden="true" />
              <span className="min-w-0 flex-1 truncate"><span className="font-semibold">Du bist am Zug</span> · {g.participants.join(' vs. ')}</span>
              <ChevronRight className="size-5 text-subtle-foreground" aria-hidden="true" />
            </Link>
          ))}
        </div>
      )}

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {ENTRIES.map(({ to, title, text, cta, icon: Icon, tone }) => (
          <Link key={title} to={to}
            className="group flex flex-col gap-4 rounded-xl border border-border bg-surface p-6 transition-colors hover:border-primary/70">
            <span className={cn('grid size-12 place-items-center rounded-lg [&_svg]:size-6', TONE[tone])}>
              <Icon aria-hidden="true" />
            </span>
            <span className="heading text-2xl">{title}</span>
            <span className="flex-1 text-muted-foreground">{text}</span>
            <span className="font-semibold text-primary">
              {cta} <span aria-hidden="true" className="inline-block transition-transform group-hover:translate-x-1">→</span>
            </span>
          </Link>
        ))}
      </div>

      <div className="lg:max-w-3xl">
        <RecentGames limit={8} />
      </div>
    </main>
  )
}
