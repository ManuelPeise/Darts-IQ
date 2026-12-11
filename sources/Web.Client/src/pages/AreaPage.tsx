import type { GameKind } from '@/api/types'
import { AREAS } from '@/components/game/areas'
import { NewGameForm } from '@/components/game/NewGameForm'
import { RecentGames } from '@/components/game/RecentGames'
import { PageHeader } from '@/components/PageHeader'

/** Startseite eines Bereichs (Spielen oder Training): neues Spiel + letzte Spiele dieses Bereichs. */
export function AreaPage({ area }: { area: GameKind }) {
  const info = AREAS[area]
  return (
    <main className="page grid grid-cols-1 gap-6 py-5 lg:grid-cols-[minmax(0,1fr)_22rem] lg:items-start lg:py-8 xl:grid-cols-[minmax(0,1fr)_26rem]">
      <div className="flex flex-col gap-4">
        <div>
          <PageHeader title={info.title} />
          <p className="mt-1 text-muted-foreground">{info.description}</p>
        </div>
        {/* key: Formular beim Bereichswechsel neu aufbauen (andere Modi/Standardspieler) */}
        <NewGameForm key={area} area={area} />
      </div>
      <div className="lg:pt-16">
        <RecentGames kind={area} />
      </div>
    </main>
  )
}
