import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Bot, ChevronDown, Pencil, Plus, Trash2, TrendingDown, TrendingUp } from 'lucide-react'
import { botApi, botKeys, PERSONALITY_TRAITS } from '@/api/bots'
import { errorMessage } from '@/api/client'
import type { BotDto } from '@/api/types'
import { BotEditor, type BotEditorValue } from '@/components/bots/BotEditor'
import { PageHeader } from '@/components/PageHeader'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'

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
          Eigene Gegner mit Persönlichkeit. Die Fähigkeiten kommen von einer Vorlage – wie nervenstark, riskant oder konstant dein Bot ist, bestimmst du.
        </p>
      </div>

      {creating && system.data && (
        <Card>
          <h2 className="heading mb-4 text-xl">Neuer Bot</h2>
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

/** Entwicklung: was sich nach den letzten Spielen geändert hat (Lernen eigener Bots). */
function BotHistory({ botId, gamesPlayed }: { botId: number; gamesPlayed: number }) {
  const [open, setOpen] = useState(false)
  const history = useQuery({ queryKey: botKeys.history(botId), queryFn: () => botApi.history(botId), enabled: open })
  if (gamesPlayed === 0) return <p className="text-xs text-subtle-foreground">Lernt aus jedem beendeten Spiel – langsam und in kleinen Schritten.</p>

  const changed = history.data?.filter((h) => h.changes.length > 0) ?? []
  return (
    <div className="flex flex-col gap-2">
      <button type="button" aria-expanded={open} onClick={() => setOpen((o) => !o)}
        className="flex items-center gap-1.5 self-start text-sm font-semibold text-primary">
        Entwicklung <ChevronDown className={open ? 'size-4 rotate-180 transition-transform' : 'size-4 transition-transform'} aria-hidden="true" />
      </button>
      {open && history.isLoading && <p className="text-sm text-muted-foreground">Lädt …</p>}
      {open && history.data && changed.length === 0 && (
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
