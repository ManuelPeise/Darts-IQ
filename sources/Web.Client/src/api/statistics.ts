import { api } from './client'
import type {
  CheckoutStatsDto,
  HeatmapDto,
  StatisticsPeriod,
  StatisticsQuery,
  TrainingStatsDto,
  TrendPointDto,
  X01DetailsDto,
  X01OverviewDto,
} from './types'

/** "me" = eigener Benutzer, sonst die User-Id (nur bei freigegebenen Statistiken, sonst 404). */
export type StatsSubject = 'me' | number

function query(q: StatisticsQuery & { period?: StatisticsPeriod }) {
  const params = new URLSearchParams()
  if (q.from) params.set('from', q.from)
  if (q.to) params.set('to', q.to)
  if (q.mode) params.set('mode', q.mode)
  if (q.kind) params.set('kind', q.kind)
  if (q.excludeBotGames) params.set('excludeBotGames', 'true')
  if (q.period) params.set('period', q.period)
  const s = params.toString()
  return s ? `?${s}` : ''
}

const url = (action: string, subject: StatsSubject, q: StatisticsQuery & { period?: StatisticsPeriod }) =>
  `/api/Statistics/${action}/${subject}${query(q)}`

export const statisticsApi = {
  overview: (subject: StatsSubject, q: StatisticsQuery) => api<X01OverviewDto>('GET', url('X01Overview', subject, q)),
  details: (subject: StatsSubject, q: StatisticsQuery) => api<X01DetailsDto>('GET', url('X01Details', subject, q)),
  trend: (subject: StatsSubject, q: StatisticsQuery, period: StatisticsPeriod) =>
    api<TrendPointDto[]>('GET', url('X01Trend', subject, { ...q, period })),
  checkout: (subject: StatsSubject, q: StatisticsQuery) => api<CheckoutStatsDto>('GET', url('Checkout', subject, q)),
  heatmap: (subject: StatsSubject, q: StatisticsQuery) => api<HeatmapDto>('GET', url('Heatmap', subject, q)),
  training: (subject: StatsSubject, q: StatisticsQuery) => api<TrainingStatsDto>('GET', url('Training', subject, q)),
}
