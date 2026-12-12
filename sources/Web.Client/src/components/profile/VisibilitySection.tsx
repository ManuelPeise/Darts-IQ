import { errorMessage } from '@/api/client'
import { profileApi } from '@/api/profile'
import type { ProfileField, ProfileVisibility, UserProfileDto } from '@/api/types'
import { Card } from '@/components/ui/card'
import { Segmented } from '@/components/ui/segmented'
import { SwitchRow } from '@/components/ui/switch-row'
import { SectionTitle, useProfileUpdate } from './profileShared'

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

export function VisibilitySection({ profile }: { profile: UserProfileDto }) {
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
