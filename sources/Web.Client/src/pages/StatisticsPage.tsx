import { PageHeader } from '@/components/PageHeader'
import { StatisticsView } from '@/components/stats/StatisticsView'

export function StatisticsPage() {
  return (
    <main className="mx-auto flex w-full max-w-lg flex-col gap-5 px-4 py-5">
      <PageHeader title="Statistiken" />
      <StatisticsView subject="me" />
    </main>
  )
}
