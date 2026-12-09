import { Link, NavLink, Outlet } from 'react-router'
import { ChartLine, Target } from 'lucide-react'
import { useAuth } from '@/auth/AuthContext'
import { LogoMark } from '@/components/Logo'
import { Button } from '@/components/ui/button'
import { cn } from '@/lib/utils'
import { UserMenu } from './UserMenu'

const NAV = [
  { to: '/', label: 'Spielen', icon: Target, end: true },
  { to: '/statistics', label: 'Statistiken', icon: ChartLine, end: false },
]

/** App-Bar oben (Logo, Navigation, Benutzermenü) für alle Seiten außer der Spielansicht. */
export function AppLayout() {
  const { user } = useAuth()

  return (
    <div className="flex min-h-full flex-col">
      <header className="sticky top-0 z-40 border-b border-border bg-background/85 pt-[env(safe-area-inset-top)] backdrop-blur-md">
        <div className="mx-auto flex h-16 w-full max-w-5xl items-center gap-2 px-4">
          <Link to="/" className="mr-2 flex items-center gap-2.5 rounded-md">
            <LogoMark />
            <span className="font-display text-lg font-bold tracking-tight max-[380px]:sr-only">Darts-IQ</span>
          </Link>
          {user && (
            <nav aria-label="Hauptnavigation" className="flex flex-1 items-center gap-1">
              {NAV.map(({ to, label, icon: Icon, end }) => (
                <NavLink
                  key={to}
                  to={to}
                  end={end}
                  className={({ isActive }) =>
                    cn(
                      'flex h-10 items-center gap-2 rounded-md px-3 text-[15px] font-semibold text-muted-foreground transition-colors hover:text-foreground [&_svg]:size-5',
                      isActive && 'bg-surface-2 text-foreground',
                    )
                  }
                >
                  <Icon aria-hidden="true" />
                  <span className="max-sm:sr-only">{label}</span>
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
