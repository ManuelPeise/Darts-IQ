import { useEffect, useRef, type ReactNode } from 'react'
import { Link, useNavigate } from 'react-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Check, ChevronRight, Hourglass, X } from 'lucide-react'
import { errorMessage } from '@/api/client'
import { onlineApi, onlineKeys } from '@/api/online'
import { MODE_INFO } from '@/components/game/modes'
import { Button } from '@/components/ui/button'
import { live } from '@/live/connection'
import { cn } from '@/lib/utils'
import { describeSettings, minutesLeft } from './format'

function Panel({ title, children, count }: { title: string; count?: number; children: ReactNode }) {
  return (
    <section className="flex flex-col gap-3">
      <h2 className="flex items-center gap-2 font-display text-lg font-bold">
        {title}
        {count !== undefined && count > 0 && <span className="rounded-full bg-primary px-2 text-sm text-primary-foreground">{count}</span>}
      </h2>
      {children}
    </section>
  )
}

const row = 'flex items-center gap-3 rounded-lg border border-border bg-surface px-4 py-3'

/**
 * Einladungen an mich, eigene wartende Spiele, laufende Spiele und Lobby – live aktualisiert.
 * Startet ein Spiel, an dem ich beteiligt bin, geht es automatisch zur Spielansicht.
 */
export function OnlinePanels() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const overview = useQuery({ queryKey: onlineKeys.overview, queryFn: onlineApi.overview })
  const lobby = useQuery({ queryKey: onlineKeys.lobby, queryFn: onlineApi.lobby })

  // Eigenes wartendes Spiel wurde gestartet (Gegner hat angenommen/ist beigetreten) → direkt ins Spiel.
  const waitingIds = useRef(new Set<number>())
  waitingIds.current = new Set(overview.data?.waitingMatches.map((m) => m.matchId))
  useEffect(
    () =>
      live.on('onlineChanged', (e) => {
        if (e.gameId && e.matchId && waitingIds.current.has(e.matchId)) navigate(`/game/${e.gameId}`)
      }),
    [navigate],
  )

  const refresh = () => void queryClient.invalidateQueries({ queryKey: onlineKeys.all })
  const goToGame = (gameId?: number) => (gameId ? navigate(`/game/${gameId}`) : refresh())

  const accept = useMutation({ mutationFn: onlineApi.accept, onSuccess: (m) => goToGame(m.gameId), onError: refresh })
  const decline = useMutation({ mutationFn: onlineApi.decline, onSuccess: refresh })
  const cancel = useMutation({ mutationFn: onlineApi.cancel, onSuccess: refresh })
  const join = useMutation({ mutationFn: onlineApi.join, onSuccess: (m) => goToGame(m.gameId), onError: refresh })
  const error = accept.error ?? decline.error ?? cancel.error ?? join.error

  const o = overview.data
  return (
    <div className="flex flex-col gap-6">
      {error && <p role="alert" className="text-sm text-destructive">{errorMessage(error)}</p>}

      {o && o.invitations.length > 0 && (
        <Panel title="Einladungen" count={o.invitations.length}>
          <ul className="flex flex-col gap-2">
            {o.invitations.map((i) => (
              <li key={i.invitationId} className={cn(row, 'border-primary')}>
                <div className="min-w-0 flex-1">
                  <p className="truncate font-semibold">{i.from.username} lädt dich ein</p>
                  <p className="truncate text-sm text-muted-foreground">{describeSettings(i.mode, i.x01, i.cricket)} · noch {minutesLeft(i.expiresAt)} min</p>
                </div>
                <Button size="icon" variant="ghost" aria-label={`Einladung von ${i.from.username} ablehnen`}
                  disabled={decline.isPending} onClick={() => decline.mutate(i.invitationId)}><X /></Button>
                <Button aria-label={`Einladung von ${i.from.username} annehmen`} disabled={accept.isPending}
                  onClick={() => accept.mutate(i.invitationId)}><Check aria-hidden="true" />Annehmen</Button>
              </li>
            ))}
          </ul>
        </Panel>
      )}

      {o && o.activeGames.length > 0 && (
        <Panel title="Laufende Spiele" count={o.activeGames.filter((g) => g.isMyTurn).length}>
          <ul className="flex flex-col gap-2">
            {o.activeGames.map((g) => (
              <li key={g.gameId}>
                <Link to={`/game/${g.gameId}`} className={cn(row, 'hover:bg-surface-2', g.isMyTurn && 'border-success')}>
                  <div className="min-w-0 flex-1">
                    <p className="truncate font-semibold">{g.participants.join(' vs. ')}</p>
                    <p className="text-sm text-muted-foreground">
                      {MODE_INFO[g.mode].label} · {g.isMyTurn ? <span className="font-semibold text-success">Du bist am Zug</span> : 'Gegner ist am Zug'}
                    </p>
                  </div>
                  <ChevronRight className="size-5 text-subtle-foreground" aria-hidden="true" />
                </Link>
              </li>
            ))}
          </ul>
        </Panel>
      )}

      {o && o.waitingMatches.length > 0 && (
        <Panel title="Warte auf Mitspieler">
          <ul className="flex flex-col gap-2">
            {o.waitingMatches.map((m) => (
              <li key={m.matchId} className={row}>
                <Hourglass className="size-5 shrink-0 animate-pulse text-warning" aria-hidden="true" />
                <div className="min-w-0 flex-1">
                  <p className="truncate font-semibold">
                    {m.invitedPlayers.length > 0 ? `Eingeladen: ${m.invitedPlayers.map((p) => p.username).join(', ')}` : 'Offen in der Lobby'}
                  </p>
                  <p className="truncate text-sm text-muted-foreground">{describeSettings(m.mode, m.x01, m.cricket)}{m.isPublic ? ' · Lobby' : ''}</p>
                </div>
                <Button variant="ghost" disabled={cancel.isPending} onClick={() => cancel.mutate(m.matchId)}>Abbrechen</Button>
              </li>
            ))}
          </ul>
        </Panel>
      )}

      <Panel title="Lobby">
        {lobby.data?.length === 0 && <p className="text-muted-foreground">Gerade wartet niemand. Stell selbst ein Spiel in die Lobby.</p>}
        <ul className="flex flex-col gap-2">
          {lobby.data?.map((m) => (
            <li key={m.matchId} className={row}>
              <div className="min-w-0 flex-1">
                <p className="truncate font-semibold">{m.host.username}</p>
                <p className="truncate text-sm text-muted-foreground">{describeSettings(m.mode, m.x01, m.cricket)}</p>
              </div>
              <Button variant="secondary" aria-label={`Spiel von ${m.host.username} beitreten`} disabled={join.isPending}
                onClick={() => join.mutate(m.matchId)}>Beitreten</Button>
            </li>
          ))}
        </ul>
      </Panel>
    </div>
  )
}
