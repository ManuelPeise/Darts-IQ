import { useState, type ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { ApiError, errorMessage } from '@/api/client'
import { statisticsApi, type StatsSubject } from '@/api/statistics'
import type { GameKind, StatisticsPeriod, StatisticsQuery } from '@/api/types'
import { Card } from '@/components/ui/card'
import { Segmented } from '@/components/ui/segmented'
import { SwitchRow } from '@/components/ui/switch-row'
import { DoublesList } from './DoublesList'
import { HeatmapBoard } from './HeatmapBoard'
import { StatTile } from './StatTile'
import { TrendChart } from './TrendChart'
import { fmt1, fmtInt, fmtPct } from './format'

type Range = '30' | '90' | '365' | 'all'

const RANGE_PERIOD: Record<Range, StatisticsPeriod> = { '30': 'Day', '90': 'Week', '365': 'Month', all: 'Month' }

type AreaFilter = 'all' | GameKind

function rangeQuery(range: Range, excludeBotGames: boolean, area: AreaFilter): StatisticsQuery {
  const kind = area === 'all' ? undefined : area
  if (range === 'all') return { excludeBotGames, kind }
  const from = new Date()
  from.setUTCHours(0, 0, 0, 0)
  from.setUTCDate(from.getUTCDate() - Number(range))
  return { from: from.toISOString(), excludeBotGames, kind }
}

function Section({ title, hint, children }: { title: string; hint?: string; children: ReactNode }) {
  return (
    <Card className="flex flex-col gap-4">
      <div>
        <h2 className="font-display text-lg font-bold">{title}</h2>
        {hint && <p className="text-sm text-muted-foreground">{hint}</p>}
      </div>
      {children}
    </Card>
  )
}

/** Komplette Statistik eines Spielers – für die eigene Seite und das Spielerprofil. */
export function StatisticsView({ subject }: { subject: StatsSubject }) {
  const [range, setRange] = useState<Range>('90')
  const [excludeBots, setExcludeBots] = useState(false)
  const [area, setArea] = useState<AreaFilter>('all')
  const q = rangeQuery(range, excludeBots, area)
  const period = RANGE_PERIOD[range]
  const key = ['statistics', subject, range, excludeBots, area]

  const summary = useQuery({ queryKey: [...key, 'x01'], queryFn: () => statisticsApi.x01(subject, q), retry: false })
  const enabled = summary.isSuccess
  const trend = useQuery({ queryKey: [...key, 'trend'], queryFn: () => statisticsApi.trend(subject, q, period), enabled })
  const doubles = useQuery({ queryKey: [...key, 'doubles'], queryFn: () => statisticsApi.doubles(subject, q), enabled })
  const heatmap = useQuery({ queryKey: [...key, 'heatmap'], queryFn: () => statisticsApi.heatmap(subject, q), enabled })
  const training = useQuery({ queryKey: [...key, 'training'], queryFn: () => statisticsApi.training(subject, q), enabled })

  if (summary.error instanceof ApiError && summary.error.status === 404) {
    return <Card className="text-muted-foreground">Dieser Spieler teilt seine Statistiken nicht.</Card>
  }

  const s = summary.data
  const t = training.data
  const loading = <p className="py-6 text-center text-muted-foreground">Lädt …</p>

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-col gap-2 lg:flex-row lg:flex-wrap lg:items-center lg:gap-x-6">
        <Segmented<AreaFilter>
          className="lg:w-[24rem]"
          label="Bereich"
          value={area}
          onChange={setArea}
          options={[
            { value: 'all', label: 'Alle' },
            { value: 'Local', label: 'Lokal' },
            { value: 'Online', label: 'Online' },
            { value: 'Training', label: 'Training' },
          ]}
        />
        <Segmented<Range>
          className="lg:w-[28rem]"
          label="Zeitraum"
          value={range}
          onChange={setRange}
          options={[
            { value: '30', label: '30 Tage' },
            { value: '90', label: '90 Tage' },
            { value: '365', label: '1 Jahr' },
            { value: 'all', label: 'Gesamt' },
          ]}
        />
        <div className="lg:w-80"><SwitchRow id={`exclude-bots-${subject}`} label="Spiele gegen Bots ausblenden" checked={excludeBots} onChange={setExcludeBots} /></div>
      </div>

      {summary.error && <p role="alert" className="text-destructive">{errorMessage(summary.error)}</p>}
      {summary.isLoading && loading}

      {s && (
        <>
          <div className="grid grid-cols-2 gap-2.5 md:grid-cols-4">
            <StatTile large label="3-Dart-Ø" value={fmt1(s.threeDartAverage)} accent="primary" hint={`${fmtInt(s.dartsThrown)} Darts`} />
            <StatTile large label="First 9 Ø" value={fmt1(s.first9Average)} accent="success" />
            <StatTile label="Checkout" value={fmtPct(s.checkoutRate)} hint={`${s.checkoutHits}/${s.checkoutAttempts}`} />
            <StatTile label="Höchstes Finish" value={fmtInt(s.highestFinish)} />
            <StatTile label="Matches" value={`${s.matchesWon}/${s.matchesPlayed}`} hint="gewonnen / gespielt" />
            <StatTile label="Legs" value={`${s.legsWon}/${s.legsPlayed}`} hint="gewonnen / gespielt" />
            <StatTile label="Bestes Leg" value={s.bestLegDarts ? `${s.bestLegDarts} Darts` : '–'} hint={s.bestLegAverage ? `Ø ${fmt1(s.bestLegAverage)}` : undefined} />
            <div className="grid grid-cols-3 gap-1 rounded-lg bg-surface p-3.5 text-center">
              {[
                ['180', s.count180],
                ['140+', s.count140Plus],
                ['100+', s.count100Plus],
              ].map(([label, n]) => (
                <div key={label} className="flex flex-col gap-1">
                  <span className="text-xs text-muted-foreground">{label}</span>
                  <span className="font-display text-2xl font-bold tabular">{n}</span>
                </div>
              ))}
            </div>
          </div>

          <div className="grid gap-4 lg:grid-cols-2">
          <div className="lg:col-span-2">
          <Section title="Verlauf" hint={period === 'Day' ? 'Je Tag' : period === 'Week' ? 'Je Woche' : 'Je Monat'}>
            {trend.data ? <TrendChart points={trend.data} period={period} /> : loading}
          </Section>
          </div>

          <Section title="Doppelquoten" hint="Checkout-Versuche je Doppel (Double Out)">
            {doubles.data ? <DoublesList doubles={doubles.data} /> : loading}
          </Section>

          <Section title="Heatmap" hint="Wohin die Darts gehen – alle Spielmodi">
            {heatmap.data ? <HeatmapBoard heatmap={heatmap.data} /> : loading}
          </Section>

          <Section title="Training">
            {!t ? loading : (
              <div className="flex flex-col gap-4">
                <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-3">
                  <StatTile label="Bob's 27 Bestwert" value={fmtInt(t.bobs27.bestScore)} hint={`${t.bobs27.games} Spiele · Ø ${fmt1(t.bobs27.averageScore)}`} />
                  <StatTile label="Around the Clock" value={t.aroundTheClock.bestDarts ? `${t.aroundTheClock.bestDarts} Darts` : '–'} hint={`${t.aroundTheClock.completed}/${t.aroundTheClock.games} geschafft`} />
                  <StatTile label="Cricket MPR" value={fmt1(t.cricket.marksPerRound)} hint={`${t.cricket.legsWon}/${t.cricket.legsPlayed} Legs gewonnen`} />
                </div>
                {t.segmentTraining.length > 0 && (
                  <ul className="divide-y divide-border">
                    {t.segmentTraining.map((seg) => (
                      <li key={seg.target} className="flex items-center gap-3 py-2.5">
                        <span className="w-14 font-display text-lg font-bold">{seg.target}</span>
                        <span className="flex-1 text-sm text-muted-foreground">{seg.sessions} Einheiten · {seg.hits}/{seg.darts}</span>
                        <span className="text-right tabular">
                          <b>{fmtPct(seg.hitRate)}</b>
                          <span className="block text-xs text-subtle-foreground">best {fmtPct(seg.bestSessionHitRate)}</span>
                        </span>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            )}
          </Section>
          </div>
        </>
      )}
    </div>
  )
}
