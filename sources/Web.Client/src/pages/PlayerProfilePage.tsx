import { useParams } from 'react-router'
import { useQuery } from '@tanstack/react-query'
import { ApiError, errorMessage } from '@/api/client'
import { profileApi } from '@/api/profile'
import { useAuth } from '@/auth/AuthContext'
import { Avatar } from '@/components/Avatar'
import { StatisticsView } from '@/components/stats/StatisticsView'
import { PageHeader } from '@/components/PageHeader'
import { Card } from '@/components/ui/card'
import { countryName } from '@/lib/countries'

/** Profil eines Spielers – zeigt nur, was er freigegeben hat. Öffentliche Profile auch ohne Anmeldung. */
export function PlayerProfilePage() {
  const userId = Number(useParams().userId)
  const { user } = useAuth()
  const profile = useQuery({
    queryKey: ['profile', userId, !!user],
    queryFn: () => profileApi.user(userId),
    enabled: Number.isFinite(userId),
    retry: false,
  })

  const p = profile.data
  const realName = [p?.firstName, p?.lastName].filter(Boolean).join(' ')
  const facts = p
    ? [
        realName && { label: 'Name', value: realName },
        p.country && { label: 'Land', value: countryName(p.country) },
        p.age !== undefined && { label: 'Alter', value: `${p.age} Jahre` },
        p.dateOfBirth && { label: 'Geburtsdatum', value: new Date(p.dateOfBirth).toLocaleDateString('de-DE') },
      ].filter((f): f is { label: string; value: string } => !!f)
    : []

  return (
    <main className="page flex flex-col gap-5 py-5 lg:py-8">
      <PageHeader title="Spielerprofil" />
      {profile.isLoading && <p className="text-muted-foreground">Lädt …</p>}
      {profile.error && (
        <Card className="text-muted-foreground">
          {profile.error instanceof ApiError && profile.error.status === 404
            ? user
              ? 'Dieses Profil gibt es nicht oder es ist nicht sichtbar.'
              : 'Dieses Profil ist nicht öffentlich. Melde dich an, um es eventuell zu sehen.'
            : errorMessage(profile.error)}
        </Card>
      )}
      {p && (
        <div className="grid gap-5 lg:grid-cols-[22rem_minmax(0,1fr)] lg:items-start xl:grid-cols-[26rem_minmax(0,1fr)]">
          <div className="flex flex-col gap-5 lg:sticky lg:top-24">
          <Card className="flex flex-col items-center gap-3 py-8 text-center">
            <Avatar name={p.displayName} pictureUrl={p.profilePictureUrl} className="size-28 text-4xl" />
            <h2 className="font-display text-3xl font-bold tracking-tight">{p.displayName}</h2>
            {p.bio && <p className="max-w-prose whitespace-pre-line text-muted-foreground">{p.bio}</p>}
          </Card>
          {facts.length > 0 && (
            <Card className="p-0">
              <dl className="divide-y divide-border">
                {facts.map((f) => (
                  <div key={f.label} className="flex justify-between gap-4 px-5 py-3.5">
                    <dt className="text-muted-foreground">{f.label}</dt>
                    <dd className="text-right font-medium">{f.value}</dd>
                  </div>
                ))}
              </dl>
            </Card>
          )}
          </div>
          {user && (
            <section className="flex flex-col gap-3">
              <h2 className="font-display text-xl font-bold">Statistiken</h2>
              <StatisticsView subject={user.id === p.userId ? 'me' : p.userId} />
            </section>
          )}
        </div>
      )}
    </main>
  )
}
