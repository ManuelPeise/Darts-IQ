import { Link, NavLink, Outlet } from 'react-router'
import { ChartLine } from 'lucide-react'
import { AREAS, AREA_ORDER } from '@/components/game/areas'
import { useAuth } from '@/auth/AuthContext'
import { LogoMark } from '@/components/Logo'
import { Button } from '@/components/ui/button'
import { cn } from '@/lib/utils'
import { UserMenu } from './UserMenu'

const NAV = [
  ...AREA_ORDER.map((kind) => ({ to: AREAS[kind].path, label: AREAS[kind].label, icon: AREAS[kind].icon })),
  { to: '/statistics', label: 'Statistiken', icon: ChartLine },
]

/** App-Bar oben (Logo, Navigation, Benutzermenü) für alle Seiten außer der Spielansicht. */
export function AppLayout() {
  const { user } = useAuth()

  return (
    <div className="flex min-h-full flex-col">
      <header className="sticky top-0 z-40 border-b border-border bg-background/85 pt-[env(safe-area-inset-top)] backdrop-blur-md">
        <div className="page flex h-16 items-center gap-2">
          <Link to="/" className="mr-2 flex items-center gap-2.5 rounded-md">
            <LogoMark />
            <span className="font-display text-lg font-bold tracking-tight max-[380px]:sr-only">Darts-IQ</span>
          </Link>
          {user && (
            <nav aria-label="Hauptnavigation" className="flex flex-1 items-center gap-1">
              {NAV.map(({ to, label, icon: Icon }) => (
                <NavLink
                  key={to}
                  to={to}
                  className={({ isActive }) =>
                    cn(
                      'flex h-10 items-center gap-2 rounded-md px-2.5 text-[15px] sm:px-3 font-semibold text-muted-foreground transition-colors hover:text-foreground [&_svg]:size-5',
                      isActive && 'bg-surface-2 text-foreground',
                    )
                  }
                >
                  <Icon aria-hidden="true" />
                  <span className="max-md:sr-only">{label}</span>
                </NavLink>
              ))}
            </nav>
          )}
          <div className="ml-auto">
            {user ? (
              <UserMenu user={user} />
            ) : (
              <Button asChild size="default"><Link to="/login">Anmelden</Link></Button>
            )}
          </div>
        </div>
      </header>
      <div className="flex-1">
        <Outlet />
      </div>
    </div>
  )
}
