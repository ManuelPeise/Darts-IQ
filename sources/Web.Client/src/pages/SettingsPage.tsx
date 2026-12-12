import { Link } from 'react-router'
import { useQuery } from '@tanstack/react-query'
import { ExternalLink } from 'lucide-react'
import { errorMessage } from '@/api/client'
import { profileApi } from '@/api/profile'
import { DevicesSection } from '@/components/devices/DevicesSection'
import { PageHeader } from '@/components/PageHeader'
import { PROFILE_KEY } from '@/components/profile/profileShared'
import { VisibilitySection } from '@/components/profile/VisibilitySection'
import { Button } from '@/components/ui/button'

/** Einstellungen: Privatsphäre (Sichtbarkeit des Profils und Freigaben) und Eingabegeräte (Board, QR-Kopplung). */
export function SettingsPage() {
  const profile = useQuery({ queryKey: PROFILE_KEY, queryFn: profileApi.me })

  return (
    <main className="page flex flex-col gap-5 py-5 lg:py-8">
      <PageHeader
        title="Einstellungen"
        action={
          profile.data && (
            <Button asChild variant="ghost" size="icon" aria-label="Öffentliche Ansicht">
              <Link to={`/players/${profile.data.userId}`}><ExternalLink /></Link>
            </Button>
          )
        }
      />
      <div className="grid grid-cols-1 gap-5 lg:grid-cols-2 lg:items-start">
        <section aria-label="Privatsphäre" className="flex flex-col gap-5">
          {profile.isLoading && <p className="text-muted-foreground">Lädt …</p>}
          {profile.error && <p role="alert" className="text-destructive">{errorMessage(profile.error)}</p>}
          {profile.data && <VisibilitySection profile={profile.data} />}
        </section>
        <section aria-label="Eingabegeräte" className="flex flex-col gap-5">
          <DevicesSection />
        </section>
      </div>
    </main>
  )
}
