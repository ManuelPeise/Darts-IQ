import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { errorMessage } from '@/api/client'
import { onlineApi, onlineKeys } from '@/api/online'
import type { GameMode, OnlineStarter, X01OutMode } from '@/api/types'
import { AREAS } from '@/components/game/areas'
import { MODE_INFO } from '@/components/game/modes'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Segmented } from '@/components/ui/segmented'
import { SwitchRow } from '@/components/ui/switch-row'
import { cn } from '@/lib/utils'

/** Spiel gegen Mitspieler mit Konto ausschreiben: per Einladung und/oder öffentlich in der Lobby. */
export function OnlineMatchForm({ onCreated }: { onCreated?: () => void }) {
  const queryClient = useQueryClient()
  const modes = AREAS.Match.modes

  const [mode, setMode] = useState<GameMode>('X01')
  const [startScore, setStartScore] = useState(501)
  const [outMode, setOutMode] = useState<X01OutMode>('Double')
  const [legsToWin, setLegsToWin] = useState(3)
  const [invite, setInvite] = useState('')
  const [isPublic, setIsPublic] = useState(false)
  const [starter, setStarter] = useState<OnlineStarter>('Random')

  const create = useMutation({
    mutationFn: () =>
      onlineApi.create({
        mode,
        x01: mode === 'X01' ? { startScore, outMode, legsToWin } : undefined,
        cricket: mode === 'Cricket' ? { legsToWin } : undefined,
        inviteUsername: invite.trim() || undefined,
        isPublic,
        starter,
      }),
    onSuccess: () => {
      setInvite('')
      void queryClient.invalidateQueries({ queryKey: onlineKeys.all })
      onCreated?.()
    },
  })

  const canSubmit = isPublic || invite.trim().length >= 3

  return (
    <Card className="flex flex-col gap-6">
      <div className="grid grid-cols-2 gap-2 sm:grid-cols-3" role="radiogroup" aria-label="Spielmodus">
        {modes.map((m) => (
          <button key={m} type="button" role="radio" aria-checked={mode === m} onClick={() => setMode(m)}
            className={cn('flex min-h-16 flex-col items-start gap-1 rounded-lg border-2 bg-surface-2 p-3 text-left transition-colors',
              mode === m ? 'border-primary' : 'border-transparent hover:border-border-strong')}>
            <span className="font-display text-base font-bold">{MODE_INFO[m].label}</span>
          </button>
        ))}
      </div>

      <div className="grid gap-6 md:grid-cols-2 md:gap-8">
        <div className="flex flex-col gap-5">
          {mode === 'X01' && (
            <>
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
            </>
          )}
          {mode !== 'AroundTheClock' && (
            <div className="flex flex-col gap-2">
              <Label>First to … Legs</Label>
              <Segmented label="Legs zum Sieg" value={legsToWin} onChange={setLegsToWin} className="bg-surface-2"
                options={[3, 5, 7, 13].map((v) => ({ value: v, label: String(v) }))} />
            </div>
          )}
        </div>

        <div className="flex flex-col gap-5">
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="invite">Mitspieler einladen</Label>
            <Input id="invite" placeholder="Benutzername" autoComplete="off" maxLength={50} value={invite} onChange={(e) => setInvite(e.target.value)} />
            <p className="text-sm text-subtle-foreground">Er bekommt die Einladung sofort in seiner App (15 Minuten gültig).</p>
          </div>
          <SwitchRow id="public" label="In die Lobby stellen" description="Jeder angemeldete Spieler kann beitreten." checked={isPublic} onChange={setIsPublic} />
          <div className="flex flex-col gap-2">
            <Label>Wer beginnt?</Label>
            <Segmented<OnlineStarter> label="Wer beginnt" value={starter} onChange={setStarter} className="bg-surface-2"
              options={[{ value: 'Host', label: 'Ich' }, { value: 'Opponent', label: 'Gegner' }, { value: 'Random', label: 'Zufall' }]} />
          </div>
        </div>
      </div>

      {create.error && <p role="alert" className="text-sm text-destructive">{errorMessage(create.error)}</p>}
      <Button size="lg" className="md:self-end md:px-10" disabled={!canSubmit || create.isPending} onClick={() => create.mutate()}>
        {create.isPending ? 'Wird ausgeschrieben …' : isPublic && !invite.trim() ? 'In die Lobby stellen' : 'Einladen'}
      </Button>
    </Card>
  )
}
