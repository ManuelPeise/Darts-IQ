import { PageHeader } from '@/components/PageHeader'
import { StatisticsView } from '@/components/stats/StatisticsView'

export function StatisticsPage() {
  return (
    <main className="page flex flex-col gap-5 py-5 lg:py-8">
      <PageHeader title="Statistiken" />
      <StatisticsView subject="me" />
    </main>
  )
}
