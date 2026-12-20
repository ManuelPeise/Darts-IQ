import { useMemo, useState, type ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { ApiError, errorMessage } from '@/api/client'
import { statisticsApi, type StatsSubject } from '@/api/statistics'
import type { StatisticsPeriod, StatisticsQuery } from '@/api/types'
import { Card } from '@/components/ui/card'
import { Segmented } from '@/components/ui/segmented'
import { SwitchRow } from '@/components/ui/switch-row'
import { cn } from '@/lib/utils'
import { AreaComparison } from './AreaComparison'
import { AREAS, mergeHeatmaps, summaryOf, type Area } from './areas'
import { BarRows } from './BarRows'
import { DoublesList } from './DoublesList'
import { HeatmapPanel } from './HeatmapPanel'
import { ModesPanel } from './ModesPanel'
import { ScoringPanel } from './ScoringPanel'
import { StatTile } from './StatTile'
import { TrendChart, type TrendMetric } from './TrendChart'
import { fmt1, fmtInt, fmtPct } from './format'

type Range = '30' | '90' | '365' | 'all'

const RANGE_PERIOD: Record<Range, StatisticsPeriod> = { '30': 'Day', '90': 'Week', '365': 'Month', all: 'Month' }
const PERIOD_HINT: Record<StatisticsPeriod, string> = { Day: 'je Tag', Week: 'je Woche', Month: 'je Monat' }

function rangeQuery(range: Range, excludeBotGames: boolean): StatisticsQuery {
  if (range === 'all') return { excludeBotGames }
  const from = new Date()
  from.setUTCHours(0, 0, 0, 0)
  from.setUTCDate(from.getUTCDate() - Number(range))
  return { from: from.toISOString(), excludeBotGames }
}

function Section({ title, hint, action, className, children }: { title: string; hint?: string; action?: ReactNode; className?: string; children: ReactNode }) {
  return (
    <Card className={cn('flex flex-col gap-4', className)}>
      <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2">
        <div>
          <h2 className="heading text-xl">{title}</h2>
          {hint && <p className="text-sm text-muted-foreground">{hint}</p>}
        </div>
        {action}
      </div>
      {children}
    </Card>
  )
}

/** Komplette Statistik eines Spielers – für die eigene Seite und das Spielerprofil. */
export function StatisticsView({ subject }: { subject: StatsSubject }) {
  const [range, setRange] = useState<Range>('90')
  const [excludeBots, setExcludeBots] = useState(false)
  const [area, setArea] = useState<Area>('total')
  const [metric, setMetric] = useState<TrendMetric>('average')
  const base = rangeQuery(range, excludeBots)
  const { kind, label: areaLabel } = AREAS.find((a) => a.value === area)!
  const q = { ...base, kind }
  const period = RANGE_PERIOD[range]
  const baseKey = ['statistics', subject, range, excludeBots]
  const key = [...baseKey, area]

  const overview = useQuery({ queryKey: [...baseKey, 'overview'], queryFn: () => statisticsApi.overview(subject, base), retry: false })
  const enabled = overview.isSuccess
  const trainingMap = useQuery({ queryKey: [...baseKey, 'heatmap', 'training'], queryFn: () => statisticsApi.heatmap(subject, { ...base, kind: 'Training' }), enabled })
  const matchMap = useQuery({ queryKey: [...baseKey, 'heatmap', 'match'], queryFn: () => statisticsApi.heatmap(subject, { ...base, kind: 'Match' }), enabled })
  const trend = useQuery({ queryKey: [...key, 'trend'], queryFn: () => statisticsApi.trend(subject, q, period), enabled })
  const details = useQuery({ queryKey: [...key, 'details'], queryFn: () => statisticsApi.details(subject, q), enabled })
  const doubles = useQuery({ queryKey: [...key, 'doubles'], queryFn: () => statisticsApi.doubles(subject, q), enabled })
  const modes = useQuery({ queryKey: [...key, 'modes'], queryFn: () => statisticsApi.training(subject, q), enabled })

  const heatmaps = useMemo(
    () => (trainingMap.data && matchMap.data
      ? { total: mergeHeatmaps(trainingMap.data, matchMap.data), training: trainingMap.data, match: matchMap.data }
      : null),
    [trainingMap.data, matchMap.data],
  )

  if (overview.error instanceof ApiError && overview.error.status === 404) {
    return <Card className="text-muted-foreground">Dieser Spieler teilt seine Statistiken nicht.</Card>
  }

  const s = overview.data && summaryOf(overview.data, area)
  const d = details.data
  const match = overview.data?.match
  const placeholder = (failed: boolean) => (
    <p className="py-6 text-center text-muted-foreground">{failed ? 'Konnte nicht geladen werden.' : 'Lädt …'}</p>
  )

  return (
    <div className="@container flex flex-col gap-4">
      <div className="flex flex-col gap-2 @3xl:flex-row @3xl:items-center @3xl:justify-between @3xl:gap-6">
        <Segmented<Range>
          className="@3xl:w-[26rem]"
          label="Zeitraum"
          value={range}
          onChange={setRange}
          options={[
            { value: '30', label: '30 Tage' },
            { value: '90', label: '90 Tage' },
            { value: '365', label: '1 Jahr' },
            { value: 'all', label: 'Immer' },
          ]}
        />
        <div className="@3xl:w-72"><SwitchRow id={`exclude-bots-${subject}`} label="Spiele gegen Bots ausblenden" checked={excludeBots} onChange={setExcludeBots} /></div>
      </div>

      {overview.error && <p role="alert" className="text-destructive">{errorMessage(overview.error)}</p>}
      {overview.isLoading && placeholder(false)}

      {overview.data && s && match && (
        <>
          <AreaComparison overview={overview.data} area={area} onChange={setArea} />

          <Section title="Heatmap" hint="Wohin die Darts gehen, alle Spielmodi">
            {heatmaps ? <HeatmapPanel heatmaps={heatmaps} area={area} /> : placeholder(trainingMap.isError || matchMap.isError)}
          </Section>

          <div className="mt-2 flex items-baseline gap-3">
            <h2 className="heading text-2xl">{areaLabel} im Detail</h2>
            <span className="text-sm text-muted-foreground">Bereich oben wechseln</span>
          </div>

          <div className="grid grid-cols-2 gap-2.5 @2xl:grid-cols-4">
            {/* Training allein kennt keinen Gegner: Die Bilanz zählt auch unter „Gesamt“ nur Matches */}
            {area === 'training'
              ? <StatTile label="Legs" value={fmtInt(s.legsPlayed)} hint={`${fmtInt(s.dartsThrown)} Darts`} />
              : <StatTile label="Matches" value={`${match.matchesWon}/${match.matchesPlayed}`} hint={`gewonnen · Legs ${match.legsWon}/${match.legsPlayed}`} />}
            <StatTile label="Höchstes Finish" value={fmtInt(s.highestFinish)} />
            <StatTile label="Bestes Leg" value={s.bestLegDarts ? `${s.bestLegDarts} Darts` : '–'} hint={s.bestLegAverage ? `höchster Leg-Ø ${fmt1(s.bestLegAverage)}` : undefined} />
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

          <div className="grid gap-4 @4xl:grid-cols-2">
            <Section title="Verlauf" hint={`X01, ${PERIOD_HINT[period]}`} className="@4xl:col-span-2"
              action={
                <Segmented<TrendMetric> className="w-60" label="Kennzahl" value={metric} onChange={setMetric}
                  options={[{ value: 'average', label: 'Average' }, { value: 'checkout', label: 'Checkout' }]} />
              }>
              {trend.data ? <TrendChart points={trend.data} period={period} metric={metric} /> : placeholder(trend.isError)}
            </Section>

            <Section title="Aufnahmen" hint="Punkte je Aufnahme und Schnitt je Dart, ohne Busts">
              {d ? <ScoringPanel details={d} /> : placeholder(details.isError)}
            </Section>

            <Section title="Checkout nach Rest" hint="Chance = Aufnahme, in der ein Finish möglich war (Double Out)">
              {d ? (
                <>
                  <BarRows labelWidth="w-18" rows={d.checkouts.map((c) => ({
                    label: `${c.from}–${c.to}`, percent: c.hitRate, value: c.chances ? fmtPct(c.hitRate) : '–', hint: `${c.hits}/${c.chances}`,
                  }))} />
                  {area !== 'training' && d.legsStarted + d.legsReceived > 0 && (
                    <dl className="mt-auto grid grid-cols-2 gap-2 border-t border-border pt-4">
                      {([['Legs mit Anwurf', d.legsStartedWon, d.legsStarted], ['Legs ohne Anwurf', d.legsReceivedWon, d.legsReceived]] as const).map(([label, won, played]) => (
                        <div key={label}>
                          <dt className="text-xs text-muted-foreground">{label}</dt>
                          <dd className="font-display text-xl font-bold tabular">
                            {played ? fmtPct(Math.round((won / played) * 100)) : '–'}
                            <span className="block font-sans text-xs font-normal text-subtle-foreground">{won}/{played} gewonnen</span>
                          </dd>
                        </div>
                      ))}
                    </dl>
                  )}
                </>
              ) : placeholder(details.isError)}
            </Section>

            <Section title="Doppelquoten" hint="Darts auf das jeweilige Doppel (Double Out)">
              {doubles.data ? <DoublesList doubles={doubles.data} /> : placeholder(doubles.isError)}
            </Section>

            <Section title="Weitere Modi" hint="Cricket und Übungen">
              {modes.data ? <ModesPanel stats={modes.data} /> : placeholder(modes.isError)}
            </Section>
          </div>
        </>
      )}
    </div>
  )
}
