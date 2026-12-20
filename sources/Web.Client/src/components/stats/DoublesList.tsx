import type { DoubleStatDto } from '@/api/types'
import { BarRows } from './BarRows'
import { fmtPct } from './format'

/** Checkout-Quote je Double, nach Versuchen sortiert – die meistgespielten Doppel zuerst. */
export function DoublesList({ doubles }: { doubles: DoubleStatDto[] }) {
  if (doubles.length === 0) {
    return <p className="py-6 text-center text-muted-foreground">Noch keine Checkout-Versuche auf Doppel.</p>
  }
  const rows = [...doubles].sort((a, b) => b.attempts - a.attempts).slice(0, 8)
  return <BarRows rows={rows.map((d) => ({ label: d.double, percent: d.hitRate, value: fmtPct(d.hitRate), hint: `${d.hits}/${d.attempts}` }))} />
}
