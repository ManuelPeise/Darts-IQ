import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { BoardMatchCard } from '@/components/board/BoardMatchCard'
import { AREAS } from '@/components/game/areas'
import { NewGameForm } from '@/components/game/NewGameForm'
import { RecentGames } from '@/components/game/RecentGames'
import { OnlineMatchForm } from '@/components/online/OnlineMatchForm'
import { OnlinePanels } from '@/components/online/OnlinePanels'
import { PageHeader } from '@/components/PageHeader'
import { Segmented } from '@/components/ui/segmented'

type Opponents = 'members' | 'board' | 'device'

const FROM_URL: Record<string, Opponents> = { geraet: 'device', board: 'board' }

/**
 * Bereich "Spielen": gegen Mitspieler mit Konto (jeder gibt seine Darts selbst ein – Einladung/Lobby),
 * zusammen an einem Board (ein Gerät, auch mit Kamera) oder gegen Gäste und Bots auf diesem Gerät.
 */
export function PlayPage() {
  const info = AREAS.Match
  const [params] = useSearchParams()
  const [opponents, setOpponents] = useState<Opponents>(FROM_URL[params.get('gegner') ?? ''] ?? 'members')

  return (
    <main className="page grid grid-cols-1 gap-6 py-5 lg:grid-cols-[minmax(0,1fr)_24rem] lg:items-start lg:py-8 xl:grid-cols-[minmax(0,1fr)_28rem]">
      <div className="flex flex-col gap-4">
        <div>
          <PageHeader title={info.title} />
          <p className="mt-1 text-muted-foreground">{info.description}</p>
        </div>
        <Segmented<Opponents>
          label="Gegner"
          value={opponents}
          onChange={setOpponents}
          className="sm:w-[36rem]"
          options={[
            { value: 'members', label: 'Mitspieler einladen' },
            { value: 'board', label: 'Am Board' },
            { value: 'device', label: 'Gäste & Bots' },
          ]}
        />
        {opponents === 'members' && (
          <>
            <OnlineMatchForm />
            <p className="text-sm text-muted-foreground">
              Jeder gibt seine Darts auf dem eigenen Gerät von Hand ein. Ihr steht an derselben Scheibe oder wollt mit Kamera spielen?{' '}
              <button type="button" className="font-semibold text-primary hover:underline" onClick={() => setOpponents('board')}>Zusammen am Board spielen</button>
            </p>
          </>
        )}
        {opponents === 'board' && <BoardMatchCard />}
        {opponents === 'device' && <NewGameForm key="Match" area="Match" />}
      </div>

      <div className="flex flex-col gap-8 lg:pt-16">
        <OnlinePanels />
        <RecentGames kind="Match" />
      </div>
    </main>
  )
}
