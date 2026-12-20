import { Link, NavLink, Outlet, useLocation } from 'react-router'
import { Bot, ChartLine, House, LogOut, Target } from 'lucide-react'
import { logout } from '@/api/auth'
import { useAuth } from '@/auth/AuthContext'
import { useDevice } from '@/auth/useDevice'
import { AREAS, AREA_ORDER } from '@/components/game/areas'
import { LogoMark, Wordmark } from '@/components/Logo'
import { Button } from '@/components/ui/button'
import { cn } from '@/lib/utils'
import { UserMenu } from './UserMenu'

const NAV = [
  { to: '/', label: 'Start', icon: House, end: true },
  ...AREA_ORDER.map((kind) => ({ to: AREAS[kind].path, label: AREAS[kind].label, icon: AREAS[kind].icon, end: false })),
  { to: '/bots', label: 'Bots', icon: Bot, end: false },
  { to: '/statistics', label: 'Statistiken', icon: ChartLine, end: false },
]

/**
 * App-Bar (Logo, Navigation mit goldener Unterstreichung, Benutzer) für alle Seiten außer der Spielansicht.
 * Nicht angemeldete Besucher sehen auf "/" die Landingpage ohne App-Bar.
 */
export function AppLayout() {
  const { user } = useAuth()
  const { left } = useDevice()
  const location = useLocation()

  if (!user && location.pathname === '/') return <Outlet />

  return (
    <div className="flex min-h-full flex-col">
      <header className="sticky top-0 z-40 border-b border-border bg-background/90 pt-[env(safe-area-inset-top)] backdrop-blur-md">
        <div className="page flex h-16 items-center gap-2 lg:gap-6">
          <Link to="/" className="mr-2 flex shrink-0 items-center gap-2.5 rounded-md">
            <LogoMark />
            <Wordmark className="max-[420px]:sr-only" />
          </Link>
          {user && (
            <nav aria-label="Hauptnavigation" className="flex h-full flex-1 items-stretch gap-0.5 overflow-x-auto">
              {NAV.map(({ to, label, icon: Icon, end }) => (
                <NavLink
                  key={to}
                  to={to}
                  end={end}
                  className={({ isActive }) =>
                    cn(
                      'relative flex items-center gap-2 px-2.5 text-[15px] font-semibold whitespace-nowrap text-foreground/85 transition-colors hover:text-foreground sm:px-3 [&_svg]:size-[18px]',
                      isActive && 'text-primary after:absolute after:inset-x-2 after:bottom-0 after:h-0.5 after:rounded-full after:bg-primary',
                    )
                  }
                >
                  <Icon aria-hidden="true" />
                  <span className="max-md:sr-only">{label}</span>
                </NavLink>
              ))}
            </nav>
          )}
          <div className="ml-auto flex items-center gap-3">
            {left && <Button asChild variant="outline"><Link to="/board"><Target aria-hidden="true" /><span className="max-md:sr-only">Zum Board</span></Link></Button>}
            {user ? (
              <>
                <span className="hidden text-sm text-muted-foreground xl:inline">{user.email}</span>
                <UserMenu user={user} />
                <Button variant="ghost" size="icon" aria-label="Abmelden" onClick={() => logout()} className="max-sm:hidden">
                  <LogOut />
                </Button>
              </>
            ) : (
              <>
                <Link to="/login" className="font-semibold hover:text-primary">Anmelden</Link>
                <Button asChild variant="outline"><Link to="/register">Registrieren</Link></Button>
              </>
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
