import { useState, type ReactNode } from 'react'
import type { CheckoutRateDto, CheckoutStatsDto, X01DetailsDto } from '@/api/types'
import { BarRows } from './BarRows'
import { DoubleLens } from './DoubleLens'
import { DoublesList } from './DoublesList'
import { fmtPct } from './format'

const rate = (r: CheckoutRateDto) => ({ percent: r.hitRate, value: r.attempts ? fmtPct(r.hitRate) : '–', hint: `${r.hits}/${r.attempts}` })

function Group({ title, hint, children }: { title: string; hint: string; children: ReactNode }) {
  return (
    <section className="flex flex-col gap-3">
      <div>
        <h3 className="font-semibold">{title}</h3>
        <p className="text-sm text-muted-foreground">{hint}</p>
      </div>
      {children}
    </section>
  )
}

function Fact({ label, value, hint }: { label: string; value: string; hint: string }) {
  return (
    <div>
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="font-display text-xl font-bold tabular">
        {value}<span className="block font-sans text-xs font-normal text-subtle-foreground">{hint}</span>
      </dd>
    </div>
  )
}

const share = (n: number, total: number) => (total ? fmtPct(Math.round((n / total) * 100)) : '–')

/** Alles rund ums Ausmachen. `match`: auch die Zahlen, die einen Gegner brauchen. */
export function CheckoutPanel({ checkout: c, details: d, match }: { checkout: CheckoutStatsDto; details: X01DetailsDto; match: boolean }) {
  const [choice, setChoice] = useState<string | null>(null)
  const selected = c.doubles.find((x) => x.label === choice) ?? c.doubles[0]
  const hasOpponents = match && d.legsStarted + d.legsReceived > 0

  if (!selected && !hasOpponents) {
    return <p className="py-6 text-center text-muted-foreground">Noch keine Versuche auf ein Doppel.</p>
  }

  return (
    <div className="flex flex-col gap-6">
      {selected && (
        <div className="grid gap-5 @4xl:grid-cols-2 @4xl:gap-8">
          <DoublesList doubles={c.doubles} selected={selected.label} onSelect={setChoice} />
          <div className="@container"><DoubleLens double={selected} /></div>
        </div>
      )}
      <div className={`grid gap-6 border-t border-border pt-5 @2xl:grid-cols-2 @2xl:gap-8 ${hasOpponents ? '@5xl:grid-cols-3' : ''}`}>
        <Group title="Nach Dart" hint="Versuche mit dem 1., 2. und 3. Dart">
          <BarRows rows={c.byDart.map((r, i) => ({ label: `${i + 1}. Dart`, ...rate(r) }))} labelWidth="w-18" />
        </Group>
        <Group title="Nach Rest" hint="Aufnahmen, in denen ein Finish möglich war">
          <BarRows labelWidth="w-18" rows={d.checkouts.map((r) => ({
            label: `${r.from}–${r.to}`, percent: r.hitRate, value: r.chances ? fmtPct(r.hitRate) : '–', hint: `${r.hits}/${r.chances}`,
          }))} />
        </Group>
        {hasOpponents && (
          <Group title="Gegen Gegner" hint="Druck = der Gegner steht selbst auf einem Finish">
            <BarRows labelWidth="w-22 font-sans text-sm" rows={[{ label: 'Mit Druck', ...rate(c.underPressure) }, { label: 'Ohne Druck', ...rate(c.withoutPressure) }]} />
            <dl className="grid grid-cols-3 gap-3">
              <Fact label="Verschenkt" value={`${c.legsLostWithChance}`} hint={`von ${c.legsLost} verlorenen Legs`} />
              <Fact label="Mit Anwurf" value={share(d.legsStartedWon, d.legsStarted)} hint={`${d.legsStartedWon}/${d.legsStarted} gewonnen`} />
              <Fact label="Ohne Anwurf" value={share(d.legsReceivedWon, d.legsReceived)} hint={`${d.legsReceivedWon}/${d.legsReceived} gewonnen`} />
            </dl>
            <p className="text-xs text-subtle-foreground">Verschenkt = verloren, obwohl du mindestens einen Dart aufs Doppel hattest.</p>
          </Group>
        )}
      </div>
    </div>
  )
}
