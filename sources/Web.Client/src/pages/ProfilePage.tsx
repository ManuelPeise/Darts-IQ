import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ExternalLink, ImagePlus, Trash2 } from 'lucide-react'
import { accountApi } from '@/api/account'
import { errorMessage } from '@/api/client'
import { profileApi } from '@/api/profile'
import type { ProfileField, ProfileVisibility, UserProfileDto } from '@/api/types'
import { Avatar } from '@/components/Avatar'
import { DevicesSection } from '@/components/devices/DevicesSection'
import { PageHeader } from '@/components/PageHeader'
import { PasswordFields, passwordsValid } from '@/components/PasswordFields'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Segmented } from '@/components/ui/segmented'
import { Select } from '@/components/ui/select'
import { SwitchRow } from '@/components/ui/switch-row'
import { Textarea } from '@/components/ui/textarea'
import { COUNTRIES } from '@/lib/countries'

const PROFILE_KEY = ['profile', 'me']
const MAX_PICTURE_MB = 5

export function ProfilePage() {
  const profile = useQuery({ queryKey: PROFILE_KEY, queryFn: profileApi.me })

  return (
    <main className="page flex flex-col gap-5 py-5 lg:py-8">
      <PageHeader
        title="Profil"
        action={
          profile.data && (
            <Button asChild variant="ghost" size="icon" aria-label="Öffentliche Ansicht">
              <Link to={`/players/${profile.data.userId}`}><ExternalLink /></Link>
            </Button>
          )
        }
      />
      {profile.isLoading && <p className="text-muted-foreground">Lädt …</p>}
      {profile.error && <p role="alert" className="text-destructive">{errorMessage(profile.error)}</p>}
      {profile.data && (
        <div className="grid gap-5 grid-cols-1 lg:grid-cols-2 lg:items-start">
          <div className="flex flex-col gap-5">
            <PictureSection profile={profile.data} />
            <DetailsSection profile={profile.data} />
          </div>
          <div className="flex flex-col gap-5">
            <VisibilitySection profile={profile.data} />
            <DevicesSection />
            <PasswordSection />
          </div>
        </div>
      )}
    </main>
  )
}

function SectionTitle({ children, hint }: { children: string; hint?: string }) {
  return (
    <div>
      <h2 className="heading text-xl">{children}</h2>
      {hint && <p className="text-sm text-muted-foreground">{hint}</p>}
    </div>
  )
}

function useProfileUpdate<T>(fn: (arg: T) => Promise<UserProfileDto>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: fn,
    onSuccess: (data) => queryClient.setQueryData(PROFILE_KEY, data),
  })
}

function PictureSection({ profile }: { profile: UserProfileDto }) {
  const input = useRef<HTMLInputElement>(null)
  const [localError, setLocalError] = useState<string | null>(null)
  const upload = useProfileUpdate(profileApi.uploadPicture)
  const remove = useProfileUpdate(() => profileApi.deletePicture())
  const busy = upload.isPending || remove.isPending
  const error = localError ?? (upload.error || remove.error ? errorMessage(upload.error ?? remove.error) : null)

  function onFile(file: File | undefined) {
    setLocalError(null)
    if (!file) return
    if (!['image/jpeg', 'image/png', 'image/webp'].includes(file.type)) {
      setLocalError('Bitte ein JPEG-, PNG- oder WebP-Bild wählen.')
      return
    }
    if (file.size > MAX_PICTURE_MB * 1024 * 1024) {
      setLocalError(`Das Bild darf höchstens ${MAX_PICTURE_MB} MB groß sein.`)
      return
    }
    upload.mutate(file)
  }

  return (
    <Card className="flex items-center gap-4">
      <Avatar name={profile.displayName ?? profile.username} pictureUrl={profile.profilePictureUrl} className="size-20 text-2xl" />
      <div className="flex min-w-0 flex-1 flex-col gap-2">
        <div>
          <p className="truncate font-display text-xl font-bold">{profile.displayName ?? profile.username}</p>
          <p className="truncate text-sm text-muted-foreground">@{profile.username}</p>
        </div>
        <div className="flex flex-wrap gap-2">
          <input ref={input} type="file" accept="image/jpeg,image/png,image/webp" className="sr-only" tabIndex={-1}
            onChange={(e) => { onFile(e.target.files?.[0]); e.target.value = '' }} />
          <Button variant="secondary" disabled={busy} onClick={() => input.current?.click()}>
            <ImagePlus aria-hidden="true" />
            {upload.isPending ? 'Lädt hoch …' : profile.profilePictureUrl ? 'Ändern' : 'Bild hochladen'}
          </Button>
          {profile.profilePictureUrl && (
            <Button variant="ghost" size="icon" aria-label="Profilbild entfernen" disabled={busy} onClick={() => remove.mutate(undefined)}>
              <Trash2 />
            </Button>
          )}
        </div>
        {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
      </div>
    </Card>
  )
}

function DetailsSection({ profile }: { profile: UserProfileDto }) {
  const initial = () => ({
    displayName: profile.displayName ?? '',
    firstName: profile.firstName ?? '',
    lastName: profile.lastName ?? '',
    dateOfBirth: profile.dateOfBirth ?? '',
    country: profile.country ?? '',
    bio: profile.bio ?? '',
  })
  const [form, setForm] = useState(initial)
  const [saved, setSaved] = useState(false)
  const update = useProfileUpdate(profileApi.update)

  // Neuen Serverstand übernehmen – nur wenn sich diese Angaben geändert haben,
  // damit z. B. ein Sichtbarkeitswechsel keine ungespeicherten Eingaben verwirft.
  const serverKey = JSON.stringify(initial())
  useEffect(() => setForm(JSON.parse(serverKey)), [serverKey])

  const set = (key: keyof typeof form) => (value: string) => {
    setSaved(false)
    setForm((f) => ({ ...f, [key]: value }))
  }
  const orNull = (v: string) => (v.trim() === '' ? null : v.trim())

  function onSubmit(e: FormEvent) {
    e.preventDefault()
    update.mutate(
      {
        displayName: orNull(form.displayName),
        firstName: orNull(form.firstName),
        lastName: orNull(form.lastName),
        dateOfBirth: orNull(form.dateOfBirth),
        country: orNull(form.country),
        bio: orNull(form.bio),
      },
      { onSuccess: () => setSaved(true) },
    )
  }

  const today = new Date().toISOString().slice(0, 10)

  return (
    <Card>
      <form onSubmit={onSubmit} className="flex flex-col gap-4">
        <SectionTitle hint="Alle Angaben sind freiwillig.">Angaben</SectionTitle>
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="displayName">Anzeigename</Label>
          <Input id="displayName" maxLength={50} placeholder={profile.username} value={form.displayName} onChange={(e) => set('displayName')(e.target.value)} />
        </div>
        <div className="grid grid-cols-2 gap-3">
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="firstName">Vorname</Label>
            <Input id="firstName" autoComplete="given-name" maxLength={100} value={form.firstName} onChange={(e) => set('firstName')(e.target.value)} />
          </div>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="lastName">Nachname</Label>
            <Input id="lastName" autoComplete="family-name" maxLength={100} value={form.lastName} onChange={(e) => set('lastName')(e.target.value)} />
          </div>
        </div>
        <div className="grid grid-cols-2 gap-3">
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="dateOfBirth">Geburtsdatum</Label>
            <Input id="dateOfBirth" type="date" max={today} autoComplete="bday" value={form.dateOfBirth} onChange={(e) => set('dateOfBirth')(e.target.value)} />
          </div>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="country">Land</Label>
            <Select id="country" value={form.country} onChange={(e) => set('country')(e.target.value)}>
              <option value="">Keine Angabe</option>
              {COUNTRIES.map((c) => <option key={c.code} value={c.code}>{c.name}</option>)}
            </Select>
          </div>
        </div>
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="bio">Über mich</Label>
          <Textarea id="bio" maxLength={500} value={form.bio} onChange={(e) => set('bio')(e.target.value)} />
          <p className="text-right text-xs text-subtle-foreground">{form.bio.length}/500</p>
        </div>
        {update.error && <p role="alert" className="text-sm text-destructive">{errorMessage(update.error)}</p>}
        {saved && <p role="status" className="text-sm text-success">Gespeichert.</p>}
        <Button type="submit" disabled={update.isPending}>{update.isPending ? 'Speichert …' : 'Speichern'}</Button>
      </form>
    </Card>
  )
}

const VISIBILITY_HINT: Record<ProfileVisibility, string> = {
  Private: 'Nur du siehst dein Profil.',
  Members: 'Angemeldete Spieler sehen deinen Anzeigenamen und die freigegebenen Angaben.',
  Public: 'Alle sehen deinen Anzeigenamen und die freigegebenen Angaben – auch ohne Anmeldung.',
}

const FIELDS: { field: ProfileField; label: string }[] = [
  { field: 'ProfilePicture', label: 'Profilbild' },
  { field: 'RealName', label: 'Vor- und Nachname' },
  { field: 'Country', label: 'Land' },
  { field: 'Age', label: 'Alter' },
  { field: 'DateOfBirth', label: 'Geburtsdatum' },
  { field: 'Bio', label: 'Über mich' },
  { field: 'Statistics', label: 'Statistiken' },
]

function VisibilitySection({ profile }: { profile: UserProfileDto }) {
  const update = useProfileUpdate(profileApi.visibility)
  const shared = new Set(profile.sharedFields)

  const save = (visibility: ProfileVisibility, fields: Set<ProfileField>) =>
    update.mutate({ visibility, sharedFields: [...fields] })

  const toggle = (field: ProfileField, on: boolean) => {
    const next = new Set(shared)
    if (on) next.add(field)
    else next.delete(field)
    save(profile.visibility, next)
  }

  return (
    <Card className="flex flex-col gap-4">
      <SectionTitle hint="Änderungen werden sofort gespeichert.">Sichtbarkeit</SectionTitle>
      <Segmented<ProfileVisibility>
        label="Wer sieht dein Profil"
        value={profile.visibility}
        onChange={(v) => save(v, shared)}
        className="bg-surface-2"
        options={[
          { value: 'Private', label: 'Privat' },
          { value: 'Members', label: 'Mitglieder' },
          { value: 'Public', label: 'Öffentlich' },
        ]}
      />
      <p className="text-sm text-muted-foreground">{VISIBILITY_HINT[profile.visibility]}</p>
      <div className="flex flex-col divide-y divide-border">
        {FIELDS.map(({ field, label }) => (
          <SwitchRow key={field} id={`share-${field}`} label={label} checked={shared.has(field)}
            disabled={profile.visibility === 'Private' || update.isPending} onChange={(on) => toggle(field, on)} />
        ))}
      </div>
      {update.error && <p role="alert" className="text-sm text-destructive">{errorMessage(update.error)}</p>}
    </Card>
  )
}

function PasswordSection() {
  const navigate = useNavigate()
  const [current, setCurrent] = useState('')
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const change = useMutation({
    mutationFn: () => accountApi.changePassword(current, password),
    onSuccess: () => navigate('/login', { replace: true, state: { notice: 'Passwort geändert. Bitte melde dich neu an.' } }),
  })

  return (
    <Card>
      <form onSubmit={(e) => { e.preventDefault(); change.mutate() }} className="flex flex-col gap-4" noValidate>
        <SectionTitle hint="Danach werden alle Geräte abgemeldet.">Passwort ändern</SectionTitle>
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="current-password">Aktuelles Passwort</Label>
          <Input id="current-password" type="password" autoComplete="current-password" required value={current} onChange={(e) => setCurrent(e.target.value)} />
        </div>
        <PasswordFields password={password} confirm={confirm} onPasswordChange={setPassword} onConfirmChange={setConfirm} />
        {change.error && <p role="alert" className="text-sm text-destructive">{errorMessage(change.error)}</p>}
        <Button type="submit" variant="secondary" disabled={change.isPending || !current || !passwordsValid(password, confirm)}>
          {change.isPending ? 'Speichert …' : 'Passwort ändern'}
        </Button>
      </form>
    </Card>
  )
}
