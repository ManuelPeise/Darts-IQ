import { Globe } from 'lucide-react'
import { AREAS } from '@/components/game/areas'
import { MODE_INFO } from '@/components/game/modes'
import { PageHeader } from '@/components/PageHeader'
import { Card } from '@/components/ui/card'

/** Bereich Online – Einladungen, Lobby und Freunde folgen in #14 Teil 2 (siehe docs/online-plan.md). */
export function OnlinePage() {
  const info = AREAS.Online
  return (
    <main className="page flex flex-col gap-5 py-5 lg:py-8">
      <div>
        <PageHeader title={info.title} />
        <p className="mt-1 text-muted-foreground">{info.description}</p>
      </div>
      <Card className="flex flex-col items-center gap-4 py-12 text-center">
        <Globe className="size-12 text-subtle-foreground" aria-hidden="true" />
        <p className="font-display text-2xl font-bold">Bald verfügbar</p>
        <p className="max-w-md text-muted-foreground">
          Mitspieler einladen, offene Spiele in der Lobby finden und live gegeneinander spielen –{' '}
          {info.modes.map((m) => MODE_INFO[m].label).join(', ')}.
        </p>
      </Card>
    </main>
  )
}
