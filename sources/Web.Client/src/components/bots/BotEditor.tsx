import { useState, type FormEvent } from 'react'
import { PERSONALITY_BUDGET, PERSONALITY_TRAITS, STYLE_TEMPLATE_KEY, fitIntoBudget, personalitySum } from '@/api/bots'
import type { BotDto, BotPersonality, StyleAnalysisDto } from '@/api/types'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { cn } from '@/lib/utils'

export interface BotEditorValue {
  name: string
  baseBotKey: string
  personality: BotPersonality
}

/** Vorlage „Wie ich“ als Eintrag der Auswahl. */
function styleTemplate(style: StyleAnalysisDto): BotDto {
  return {
    key: STYLE_TEMPLATE_KEY,
    id: null,
    baseBotKey: null,
    profileVersion: 0,
    gamesPlayed: 0,
    gamesWon: 0,
    name: 'Wie ich (aus deinen Spielen)',
    archetype: 'Custom',
    description: 'Fähigkeiten aus deinen beendeten X01-Spielen',
    strengthLevel: style.strengthLevel,
    skill: style.skill,
    personality: style.personality,
  }
}

/** Vorlage „Wie ich“ ist noch gesperrt: was sie kann und wie viel dafür fehlt. */
function StyleProgress({ style }: { style: StyleAnalysisDto }) {
  const goals = [
    { label: 'Beendete X01-Spiele', value: style.gamesAnalysed, min: style.minGames },
    { label: 'Darts', value: style.darts, min: style.minDarts },
  ]
  return (
    <div className="flex flex-col gap-2 rounded-lg bg-surface-2 p-3 text-sm" role="status">
      <p className="font-semibold">„Wie ich“ – ein Bot, der spielt wie du</p>
      <p className="text-muted-foreground">
        Übernimmt Scoring, Doubles und Konstanz aus deinen Spielen. Dafür musst du noch etwas spielen – auch allein unter Training (X01) oder am Board, wenn du dort verbunden bist.
      </p>
      <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
        {goals.map((g) => (
          <div key={g.label} className="flex flex-col gap-1">
            <span className="flex justify-between text-xs text-muted-foreground"><span>{g.label}</span><span className="tabular">{Math.min(g.value, g.min)} / {g.min}</span></span>
            <div className="h-1.5 overflow-hidden rounded-full bg-surface-3" aria-hidden="true">
              <div className="h-full rounded-full bg-primary" style={{ width: `${Math.min(100, (100 * g.value) / g.min)}%` }} />
            </div>
          </div>
        ))}
      </div>
    </div>
  )
}

/**
 * Formular für eigene Bots: Name, Vorlage (bestimmt die technischen Fähigkeiten) und Persönlichkeit per Regler.
 * Das Budget zwingt zu Abwägungen – wer überall 100 will, muss woanders Abstriche machen.
 */
export function BotEditor({
  templates: systemTemplates,
  style,
  initial,
  lockTemplate,
  submitLabel,
  pending,
  error,
  onSubmit,
  onCancel,
}: {
  templates: BotDto[]
  /** Spielstil-Analyse – bei genug Spielen gibt es die Vorlage „Wie ich“. */
  style?: StyleAnalysisDto
  initial?: BotEditorValue
  /** Beim Bearbeiten bleibt die Vorlage fest (die Fähigkeiten stammen von ihr). */
  lockTemplate?: boolean
  submitLabel: string
  pending: boolean
  error?: string
  onSubmit: (value: BotEditorValue) => void
  onCancel: () => void
}) {
  const templates = style?.enough ? [styleTemplate(style), ...systemTemplates] : systemTemplates
  const first = templates.find((t) => t.key === 'choker') ?? templates[0]
  const [name, setName] = useState(initial?.name ?? '')
  const [baseBotKey, setBaseBotKey] = useState(initial?.baseBotKey ?? first?.key ?? '')
  const [personality, setPersonality] = useState<BotPersonality>(initial?.personality ?? fitIntoBudget(first.personality))

  const template = templates.find((t) => t.key === baseBotKey)
  const used = personalitySum(personality)
  const left = PERSONALITY_BUDGET - used

  const chooseTemplate = (key: string) => {
    setBaseBotKey(key)
    const t = templates.find((x) => x.key === key)
    if (t) setPersonality(fitIntoBudget(t.personality))
  }

  // Ein Regler darf höchstens so weit steigen, wie Budget übrig ist.
  const setTrait = (key: keyof BotPersonality, value: number) =>
    setPersonality((p) => ({ ...p, [key]: Math.min(value, p[key] + Math.max(0, PERSONALITY_BUDGET - personalitySum(p))) }))

  const submit = (e: FormEvent) => {
    e.preventDefault()
    onSubmit({ name: name.trim(), baseBotKey, personality })
  }

  return (
    <form onSubmit={submit} className="flex flex-col gap-5" noValidate>
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="bot-name">Name</Label>
          <Input id="bot-name" required minLength={2} maxLength={50} value={name} onChange={(e) => setName(e.target.value)} placeholder="z. B. Mini-Me" />
        </div>
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="bot-template">Vorlage (Fähigkeiten)</Label>
          <Select id="bot-template" value={baseBotKey} disabled={lockTemplate} onChange={(e) => chooseTemplate(e.target.value)}>
            {style && !style.enough && !lockTemplate && <option value={STYLE_TEMPLATE_KEY} disabled>Wie ich (noch nicht genug Spiele)</option>}
            {templates.map((t) => (
              <option key={t.key} value={t.key}>{t.name} · {'●'.repeat(t.strengthLevel)}{'○'.repeat(5 - t.strengthLevel)}</option>
            ))}
            {!templates.some((t) => t.key === baseBotKey) && <option value={baseBotKey}>Wie ich (aus deinen Spielen)</option>}
          </Select>
        </div>
      </div>
      {baseBotKey === STYLE_TEMPLATE_KEY && style?.enough && !lockTemplate && (
        <div className="rounded-lg bg-surface-2 p-3 text-sm">
          <p className="font-semibold">Aus {style.gamesAnalysed} Spielen ({style.darts} Darts)</p>
          <p className="text-muted-foreground">
            {style.scoringAverage !== null && <>Scoring {style.scoringAverage.toLocaleString('de-DE')} je Aufnahme · </>}
            {style.trebleRate !== null && <>T20 {style.trebleRate.toLocaleString('de-DE')} % · </>}
            {style.doubleRate !== null && <>Doubles {style.doubleRate.toLocaleString('de-DE')} %</>}
            {style.matchDartRate !== null && <> · Match-Darts {style.matchDartRate.toLocaleString('de-DE')} %</>}
          </p>
          {style.favoriteDoubles.length > 0 && <p className="text-muted-foreground">Lieblingsdoubles: {style.favoriteDoubles.join(', ')}</p>}
        </div>
      )}
      {style && !style.enough && !lockTemplate && <StyleProgress style={style} />}
      {template && (
        <p className="text-sm text-muted-foreground">
          Fähigkeiten: Overall {template.skill.overall} · Scoring {template.skill.scoring} · Doubles {template.skill.doubles} · Checkout {template.skill.checkout}
        </p>
      )}

      <fieldset className="flex flex-col gap-3">
        <legend className="flex w-full items-baseline justify-between gap-2 pb-2">
          <span className="font-semibold">Persönlichkeit</span>
          <span className={cn('tabular text-sm', left < 0 ? 'text-destructive' : 'text-muted-foreground')} aria-live="polite">
            {left} von {PERSONALITY_BUDGET} Punkten frei
          </span>
        </legend>
        {PERSONALITY_TRAITS.map((t) => (
          <div key={t.key} className="grid grid-cols-[8rem_minmax(0,1fr)_2.5rem] items-center gap-3">
            <label htmlFor={`trait-${t.key}`} className="text-sm font-medium" title={t.hint}>{t.label}</label>
            <input id={`trait-${t.key}`} type="range" min={0} max={100} step={5} value={personality[t.key]}
              aria-describedby={`trait-${t.key}-hint`}
              onChange={(e) => setTrait(t.key, Number(e.target.value))} className="w-full accent-[var(--primary)]" />
            <span className="tabular text-right text-sm">{personality[t.key]}</span>
            <span id={`trait-${t.key}-hint`} className="col-span-3 -mt-2 text-xs text-subtle-foreground">{t.hint}</span>
          </div>
        ))}
      </fieldset>

      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
      <div className="flex flex-wrap gap-2">
        <Button type="submit" disabled={pending || name.trim().length < 2 || left < 0}>{pending ? 'Speichert …' : submitLabel}</Button>
        <Button type="button" variant="ghost" onClick={onCancel}>Abbrechen</Button>
      </div>
    </form>
  )
}
