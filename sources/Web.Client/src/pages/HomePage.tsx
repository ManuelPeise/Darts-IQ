import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { useMutation, useQuery } from '@tanstack/react-query'
import { ChartLine, ChevronRight, LogOut } from 'lucide-react'
import { logout } from '@/api/auth'
import { gameApi } from '@/api/game'
import type { CreateParticipantRequest, X01OutMode } from '@/api/types'
import { useAuth } from '@/auth/AuthContext'
import { profileApi } from '@/api/profile'
import { Avatar } from '@/components/Avatar'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Segmented } from '@/components/ui/segmented'

type Opponent = 'Bot' | 'Guest'

const MODE_LABEL: Record<string, string> = {
  X01: 'X01',
  Cricket: 'Cricket',
  AroundTheClock: 'Around the Clock',
  Bobs27: "Bob's 27",
  SegmentTraining: 'Segment-Training',
}

export function HomePage() {
  const { user } = useAuth()
  const navigate = useNavigate()

  const [startScore, setStartScore] = useState(501)
  const [outMode, setOutMode] = useState<X01OutMode>('Double')
  const [legsToWin, setLegsToWin] = useState(3)
  const [opponent, setOpponent] = useState<Opponent>('Bot')
  const [botLevel, setBotLevel] = useState(3)
  const [guestName, setGuestName] = useState('')
  const [iStart, setIStart] = useState<'me' | 'opponent'>('me')

  const profile = useQuery({ queryKey: ['profile', 'me'], queryFn: profileApi.me })
  const games = useQuery({ queryKey: ['games'], queryFn: () => gameApi.list(1, 10) })

  const create = useMutation({
    mutationFn: () => {
      const other: CreateParticipantRequest =
        opponent === 'Bot' ? { type: 'Bot', botLevel } : { type: 'Guest', guestName: guestName.trim() || 'Gast' }
      return gameApi.create({
        mode: 'X01',
        x01: { startScore, outMode, legsToWin },
        participants: [{ type: 'User', username: user!.username }, other],
        startingParticipantIndex: iStart === 'me' ? 0 : 1,
      })
    },
    onSuccess: (state) => navigate(`/game/${state.gameId}`),
  })

  return (
    <main className="mx-auto flex w-full max-w-lg flex-col gap-6 px-4 py-5">
      <header className="flex items-center justify-between">
        <div>
          <p className="text-sm text-muted-foreground">Hallo {user?.username}</p>
          <h1 className="font-display text-2xl font-bold tracking-tight">Neues Spiel</h1>
        </div>
        <div className="flex items-center gap-2">
          <Button asChild variant="outline" size="icon" aria-label="Statistiken">
            <Link to="/statistics"><ChartLine /></Link>
          </Button>
          <Button variant="outline" size="icon" aria-label="Abmelden" onClick={() => logout()}>
            <LogOut />
          </Button>
          <Link to="/profile" aria-label="Profil" className="rounded-full">
            <Avatar name={profile.data?.displayName ?? user?.username ?? ''} pictureUrl={profile.data?.profilePictureUrl} />
          </Link>
        </div>
      </header>

      <Card className="flex flex-col gap-5">
        <div className="flex flex-col gap-2">
          <Label>Startpunkte</Label>
          <Segmented label="Startpunkte" value={startScore} onChange={setStartScore} className="bg-surface-2"
            options={[301, 501, 701].map((v) => ({ value: v, label: String(v) }))} />
        </div>
        <div className="flex flex-col gap-2">
          <Label>Check-out</Label>
          <Segmented label="Check-out" value={outMode} onChange={setOutMode} className="bg-surface-2"
            options={[{ value: 'Double', label: 'Double Out' }, { value: 'Straight', label: 'Straight Out' }]} />
        </div>
        <div className="flex flex-col gap-2">
          <Label>First to … Legs</Label>
          <Segmented label="Legs zum Sieg" value={legsToWin} onChange={setLegsToWin} className="bg-surface-2"
            options={[3, 5, 7, 13].map((v) => ({ value: v, label: String(v) }))} />
        </div>
        <div className="flex flex-col gap-2">
          <Label>Gegner</Label>
          <Segmented label="Gegner" value={opponent} onChange={setOpponent} className="bg-surface-2"
            options={[{ value: 'Bot', label: 'Bot' }, { value: 'Guest', label: 'Gast' }]} />
        </div>
        {opponent === 'Bot' ? (
          <div className="flex flex-col gap-2">
            <Label>Bot-Stärke</Label>
            <Segmented label="Bot-Stärke" value={botLevel} onChange={setBotLevel} className="bg-surface-2"
              activeClassName="bg-primary text-primary-foreground"
              options={[1, 2, 3, 4, 5].map((v) => ({ value: v, label: String(v) }))} />
          </div>
        ) : (
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="guest">Name des Gastes</Label>
            <Input id="guest" maxLength={50} placeholder="Gast" value={guestName} onChange={(e) => setGuestName(e.target.value)} />
          </div>
        )}
        <div className="flex flex-col gap-2">
          <Label>Wer beginnt?</Label>
          <Segmented label="Wer beginnt" value={iStart} onChange={setIStart} className="bg-surface-2"
            options={[{ value: 'me', label: 'Ich' }, { value: 'opponent', label: opponent === 'Bot' ? 'Bot' : 'Gast' }]} />
        </div>
        {create.error && <p role="alert" className="text-sm text-destructive">{create.error.message}</p>}
        <Button size="lg" onClick={() => create.mutate()} disabled={create.isPending}>
          {create.isPending ? 'Startet …' : 'Spiel starten'}
        </Button>
      </Card>

      <section className="flex flex-col gap-3">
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
                    {MODE_LABEL[g.mode] ?? g.mode} ·{' '}
                    {g.status === 'Finished' ? `Sieger: ${g.winnerName ?? '–'}` : 'läuft'} ·{' '}
                    {new Date(g.startedAt).toLocaleDateString('de-DE')}
                  </p>
                </div>
                <ChevronRight className="size-5 text-subtle-foreground" />
              </Link>
            </li>
          ))}
        </ul>
      </section>
    </main>
  )
}
