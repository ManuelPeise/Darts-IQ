import { useState } from 'react'
import { useNavigate } from 'react-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Bot, ChevronDown, Pencil, Plus, Swords, Trash2, TrendingDown, TrendingUp } from 'lucide-react'
import { botApi, botKeys, PERSONALITY_TRAITS } from '@/api/bots'
import { errorMessage } from '@/api/client'
import { gameApi } from '@/api/game'
import type { BotDto } from '@/api/types'
import { BotEditor, type BotEditorValue } from '@/components/bots/BotEditor'
import { PageHeader } from '@/components/PageHeader'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Label } from '@/components/ui/label'
import { Segmented } from '@/components/ui/segmented'
import { Select } from '@/components/ui/select'

const MAX_BOTS = 10

/** Eigene Bots: erstellen (Vorlage + Persönlichkeit), bearbeiten, löschen; System-Bots zum Vergleich. */
export function BotsPage() {
  const queryClient = useQueryClient()
  const mine = useQuery({ queryKey: botKeys.mine, queryFn: botApi.mine })
  const system = useQuery({ queryKey: botKeys.system, queryFn: botApi.system, staleTime: Infinity })
  const style = useQuery({ queryKey: botKeys.myStyle, queryFn: botApi.myStyle })
  const [creating, setCreating] = useState(false)
  const invalidate = () => queryClient.invalidateQueries({ queryKey: botKeys.all })

  const create = useMutation({
    mutationFn: (v: BotEditorValue) => botApi.create(v),
    onSuccess: () => {
      setCreating(false)
      void invalidate()
    },
  })

  return (
    <main className="page flex flex-col gap-5 py-5 lg:py-8">
      <div>
        <PageHeader
          title="Bots"
          action={!creating && (mine.data?.length ?? 0) < MAX_BOTS && system.data && (
            <Button onClick={() => setCreating(true)}><Plus aria-hidden="true" />Neuer Bot</Button>
          )}
        />
        <p className="mt-1 text-muted-foreground">
          Eigene Gegner mit Persönlichkeit. Die Fähigkeiten kommen von einer Vorlage – auch von dir selbst („Wie ich“) –, und wie nervenstark, riskant oder konstant dein Bot ist, bestimmst du.
        </p>
      </div>

      {creating && system.data && (
        <Card>
          <h2 className="heading mb-4 text-xl">Neuer Bot</h2>
          {style.error && <p role="alert" className="mb-4 text-sm text-destructive">Dein Spielstil ließ sich nicht laden: {errorMessage(style.error)}</p>}
          <BotEditor templates={system.data} style={style.data} submitLabel="Bot erstellen" pending={create.isPending}
            error={create.error ? errorMessage(create.error) : undefined}
            onSubmit={(v) => create.mutate(v)} onCancel={() => setCreating(false)} />
        </Card>
      )}

      <section className="flex flex-col gap-3" aria-label="Meine Bots">
        <h2 className="heading text-xl">Meine Bots ({mine.data?.length ?? 0}/{MAX_BOTS})</h2>
        {mine.error && <p role="alert" className="text-destructive">{errorMessage(mine.error)}</p>}
        {mine.data?.length === 0 && !creating && <p className="text-muted-foreground">Noch keine eigenen Bots.</p>}
        <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
          {mine.data?.map((b) => <OwnBotCard key={b.key} bot={b} templates={system.data ?? []} canAdoptStyle={!!style.data?.enough} onChanged={invalidate} />)}
        </div>
      </section>

      <BotDuel />

      <section className="flex flex-col gap-3" aria-label="System-Bots">
        <h2 className="heading text-xl">System-Bots</h2>
        <div className="grid grid-cols-1 gap-3 md:grid-cols-2 xl:grid-cols-4">
          {system.data?.map((b) => (
            <Card key={b.key} className="flex flex-col gap-2">
              <BotTitle bot={b} />
              <p className="text-sm text-muted-foreground">{b.description}</p>
            </Card>
          ))}
        </div>
      </section>
    </main>
  )
}

function BotTitle({ bot }: { bot: BotDto }) {
  return (
    <div className="flex items-center gap-3">
      <span className="grid size-10 shrink-0 place-items-center rounded-full bg-surface-3 text-primary" aria-hidden="true"><Bot className="size-5" /></span>
      <div className="min-w-0 flex-1">
        <p className="truncate font-display text-lg font-bold">{bot.name}</p>
        <p className="text-xs tracking-[0.2em] text-primary" aria-label={`Stärke ${bot.strengthLevel} von 5`}>
          {'●'.repeat(bot.strengthLevel)}<span className="text-subtle-foreground">{'●'.repeat(5 - bot.strengthLevel)}</span>
        </p>
      </div>
    </div>
  )
}

function OwnBotCard({ bot, templates, canAdoptStyle, onChanged }: { bot: BotDto; templates: BotDto[]; canAdoptStyle: boolean; onChanged: () => void }) {
  const [editing, setEditing] = useState(false)
  const [confirmDelete, setConfirmDelete] = useState(false)
  const update = useMutation({
    mutationFn: (v: BotEditorValue) => botApi.update(bot.id!, { name: v.name, personality: v.personality }),
    onSuccess: () => {
      setEditing(false)
      onChanged()
    },
  })
  const remove = useMutation({ mutationFn: () => botApi.remove(bot.id!), onSuccess: onChanged })
  const adopt = useMutation({ mutationFn: () => botApi.adoptStyle(bot.id!), onSuccess: onChanged })

  if (editing) {
    return (
      <Card className="md:col-span-2">
        <h3 className="heading mb-4 text-lg">{bot.name} bearbeiten</h3>
        <BotEditor templates={templates} lockTemplate submitLabel="Speichern" pending={update.isPending}
          initial={{ name: bot.name, baseBotKey: bot.baseBotKey ?? '', personality: bot.personality }}
          error={update.error ? errorMessage(update.error) : undefined}
          onSubmit={(v) => update.mutate(v)} onCancel={() => setEditing(false)} />
      </Card>
    )
  }

  return (
    <Card className="flex flex-col gap-3">
      <div className="flex items-start gap-2">
        <div className="min-w-0 flex-1"><BotTitle bot={bot} /></div>
        <Button variant="ghost" size="icon" aria-label={`${bot.name} bearbeiten`} onClick={() => setEditing(true)}><Pencil /></Button>
      </div>
      <p className="text-sm text-muted-foreground">
        {bot.description} · {bot.gamesPlayed} {bot.gamesPlayed === 1 ? 'Spiel' : 'Spiele'}, {bot.gamesWon} gewonnen · Version {bot.profileVersion}
      </p>
      <p className="text-xs text-muted-foreground">
        Overall {bot.skill.overall} · Scoring {bot.skill.scoring} · Doubles {bot.skill.doubles} · Checkout {bot.skill.checkout}
      </p>
      <dl className="grid grid-cols-2 gap-x-4 gap-y-1.5">
        {PERSONALITY_TRAITS.map((t) => (
          <div key={t.key} className="flex items-center gap-2">
            <dt className="w-24 shrink-0 text-xs text-muted-foreground">{t.label}</dt>
            <dd className="h-1.5 flex-1 overflow-hidden rounded-full bg-surface-3" aria-label={`${t.label} ${bot.personality[t.key]}`}>
              <div className="h-full rounded-full bg-primary" style={{ width: `${bot.personality[t.key]}%` }} />
            </dd>
          </div>
        ))}
      </dl>
      <BotHistory botId={bot.id!} gamesPlayed={bot.gamesPlayed} />
      {(remove.error ?? adopt.error) && <p role="alert" className="text-sm text-destructive">{errorMessage(remove.error ?? adopt.error)}</p>}
      {adopt.isSuccess && <p role="status" className="text-sm text-success">Fähigkeiten an deinen Spielstil angeglichen.</p>}
      <div className="flex flex-wrap gap-2">
        {canAdoptStyle && (
          <Button variant="outline" onClick={() => adopt.mutate()} disabled={adopt.isPending}>
            {adopt.isPending ? 'Gleicht an …' : 'An meinen Stil angleichen'}
          </Button>
        )}
        {confirmDelete ? (
          <>
            <Button variant="primary" onClick={() => remove.mutate()} disabled={remove.isPending}>Endgültig löschen</Button>
            <Button variant="ghost" onClick={() => setConfirmDelete(false)}>Abbrechen</Button>
          </>
        ) : (
          <Button variant="ghost" onClick={() => setConfirmDelete(true)}><Trash2 aria-hidden="true" />Löschen</Button>
        )}
      </div>
    </Card>
  )
}

/** Duell: zwei Bots spielen X01 gegeneinander, man schaut zu (zählt nicht fürs Lernen). */
function BotDuel() {
  const navigate = useNavigate()
  const bots = useQuery({ queryKey: botKeys.available, queryFn: botApi.available })
  const [first, setFirst] = useState('')
  const [second, setSecond] = useState('')
  const [legs, setLegs] = useState(3)
  const list = bots.data ?? []
  const a = list.find((b) => b.key === first) ?? list[0]
  const b = list.find((x) => x.key === second) ?? list.find((x) => x.key !== a?.key) ?? list[0]

  const start = useMutation({
    mutationFn: () => gameApi.create({
      mode: 'X01',
      kind: 'Match',
      x01: { startScore: 501, outMode: 'Double', legsToWin: legs },
      participants: [a, b].map((bot) => (bot.id ? { type: 'Bot', botId: bot.id } : { type: 'Bot', botKey: bot.key })),
      startingParticipantIndex: 0,
    }),
    onSuccess: (state) => navigate(`/game/${state.gameId}`),
  })

  if (list.length === 0) return null
  const option = (bot: (typeof list)[number]) => (
    <option key={bot.key} value={bot.key}>{bot.name}{bot.id ? ' (eigener)' : ''} · {'●'.repeat(bot.strengthLevel)}{'○'.repeat(5 - bot.strengthLevel)}</option>
  )

  return (
    <Card className="flex flex-col gap-4">
      <div>
        <h2 className="heading text-xl">Bot-Duell</h2>
        <p className="text-sm text-muted-foreground">Zwei Bots spielen 501 Double Out gegeneinander – du schaust zu. Duelle zählen nicht für das Lernen eigener Bots.</p>
      </div>
      <div className="grid grid-cols-1 items-end gap-3 sm:grid-cols-[minmax(0,1fr)_auto_minmax(0,1fr)]">
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="duel-first">Bot 1</Label>
          <Select id="duel-first" value={a?.key} onChange={(e) => setFirst(e.target.value)}>{list.map(option)}</Select>
        </div>
        <Swords className="mx-auto mb-3 size-5 text-primary max-sm:hidden" aria-hidden="true" />
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="duel-second">Bot 2</Label>
          <Select id="duel-second" value={b?.key} onChange={(e) => setSecond(e.target.value)}>{list.map(option)}</Select>
        </div>
      </div>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <Segmented label="First to … Legs" value={legs} onChange={setLegs} className="bg-surface-2"
          options={[3, 5].map((v) => ({ value: v, label: `First to ${v}` }))} />
        <Button onClick={() => start.mutate()} disabled={start.isPending || !a || !b}><Swords aria-hidden="true" />Duell starten</Button>
      </div>
      {start.error && <p role="alert" className="text-sm text-destructive">{errorMessage(start.error)}</p>}
    </Card>
  )
}

/** Statistik und Entwicklung: Kennzahlen und was sich nach den letzten Spielen geändert hat (Lernen eigener Bots). */
function BotHistory({ botId, gamesPlayed }: { botId: number; gamesPlayed: number }) {
  const [open, setOpen] = useState(false)
  const history = useQuery({ queryKey: botKeys.history(botId), queryFn: () => botApi.history(botId), enabled: open })
  const stats = useQuery({ queryKey: botKeys.stats(botId), queryFn: () => botApi.stats(botId), enabled: open })

  const changed = history.data?.filter((h) => h.changes.length > 0) ?? []
  return (
    <div className="flex flex-col gap-2">
      <button type="button" aria-expanded={open} onClick={() => setOpen((o) => !o)}
        className="flex items-center gap-1.5 self-start text-sm font-semibold text-primary">
        Statistik &amp; Entwicklung <ChevronDown className={open ? 'size-4 rotate-180 transition-transform' : 'size-4 transition-transform'} aria-hidden="true" />
      </button>
      {open && stats.data && stats.data.games > 0 && (
        <dl className="grid grid-cols-3 gap-2 text-center sm:grid-cols-6">
          {[
            ['Spiele', `${stats.data.wins}/${stats.data.games}`],
            ['Legs', `${stats.data.legsWon}/${stats.data.legsPlayed}`],
            ['Average', stats.data.average?.toLocaleString('de-DE') ?? '–'],
            ['Doubles', stats.data.doubleRate !== null ? `${stats.data.doubleRate.toLocaleString('de-DE')} %` : '–'],
            ['180 / 140+', `${stats.data.count180} / ${stats.data.count140Plus}`],
            ['High-Finish', stats.data.highestCheckout ?? '–'],
          ].map(([label, value]) => (
            <div key={label} className="rounded-md bg-surface-2 px-2 py-1.5">
              <dt className="text-[11px] text-muted-foreground">{label}</dt>
              <dd className="tabular font-display text-base font-bold">{value}</dd>
            </div>
          ))}
        </dl>
      )}
      {open && history.isLoading && <p className="text-sm text-muted-foreground">Lädt …</p>}
      {open && stats.data?.games === 0 && <p className="text-sm text-muted-foreground">Noch keine beendeten X01-Spiele.</p>}
      {open && gamesPlayed === 0 && <p className="text-xs text-subtle-foreground">Lernt aus jedem beendeten Spiel gegen Menschen – langsam und in kleinen Schritten.</p>}
      {open && history.data && changed.length === 0 && gamesPlayed > 0 && (
        <p className="text-sm text-muted-foreground">Noch keine sichtbaren Änderungen – Fortschritte sammeln sich erst an.</p>
      )}
      {open && changed.length > 0 && (
        <ul className="flex flex-col gap-1.5">
          {changed.map((h) => (
            <li key={h.gameId} className="rounded-md bg-surface-2 px-3 py-2 text-sm">
              <span className="text-xs text-muted-foreground">
                {new Date(h.playedAt).toLocaleDateString('de-DE')} · {h.won ? 'Sieg' : 'Niederlage'} · Version {h.profileVersion}
              </span>
              <span className="mt-1 flex flex-wrap gap-x-3 gap-y-1">
                {h.changes.map((c) => (
                  <span key={c.key} className={c.to > c.from ? 'flex items-center gap-1 text-success' : 'flex items-center gap-1 text-destructive'}>
                    {c.to > c.from ? <TrendingUp className="size-3.5" aria-hidden="true" /> : <TrendingDown className="size-3.5" aria-hidden="true" />}
                    {c.label} {c.from} → {c.to}
                  </span>
                ))}
              </span>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
