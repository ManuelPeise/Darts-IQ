import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router'
import { useQuery } from '@tanstack/react-query'
import { Download, LogOut, Settings, UserRound } from 'lucide-react'
import { logout } from '@/api/auth'
import { profileApi } from '@/api/profile'
import type { UserDto } from '@/api/types'
import { Avatar } from '@/components/Avatar'
import { useInstallPrompt } from '@/lib/pwa'

/** Avatar-Knopf mit Menü (Profil, Abmelden). Schließt bei Klick außerhalb und mit Escape. */
export function UserMenu({ user }: { user: UserDto }) {
  const [open, setOpen] = useState(false)
  const installPrompt = useInstallPrompt()
  const root = useRef<HTMLDivElement>(null)
  const profile = useQuery({ queryKey: ['profile', 'me'], queryFn: profileApi.me })
  const name = profile.data?.displayName ?? user.username

  useEffect(() => {
    if (!open) return
    const onPointer = (e: PointerEvent) => {
      if (!root.current?.contains(e.target as Node)) setOpen(false)
    }
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && setOpen(false)
    document.addEventListener('pointerdown', onPointer)
    document.addEventListener('keydown', onKey)
    return () => {
      document.removeEventListener('pointerdown', onPointer)
      document.removeEventListener('keydown', onKey)
    }
  }, [open])

  const item = 'flex h-11 items-center gap-3 rounded-md px-3 text-[15px] font-medium hover:bg-surface-2 [&_svg]:size-5 [&_svg]:text-muted-foreground'

  return (
    <div ref={root} className="relative">
      <button type="button" aria-haspopup="menu" aria-expanded={open} aria-label="Benutzermenü" onClick={() => setOpen((o) => !o)} className="rounded-full">
        <Avatar name={name} pictureUrl={profile.data?.profilePictureUrl} className="size-10" />
      </button>
      {open && (
        <div role="menu" className="absolute top-12 right-0 z-50 w-60 rounded-lg border border-border bg-surface p-1.5 shadow-xl shadow-black/40">
          <div className="px-3 pt-2 pb-3">
            <p className="truncate font-semibold">{name}</p>
            <p className="truncate text-sm text-muted-foreground">@{user.username}</p>
          </div>
          <Link role="menuitem" to="/profile" className={item} onClick={() => setOpen(false)}>
            <UserRound aria-hidden="true" /> Profil
          </Link>
          <Link role="menuitem" to="/settings" className={item} onClick={() => setOpen(false)}>
            <Settings aria-hidden="true" /> Einstellungen
          </Link>
          {installPrompt.canInstall && (
            <button role="menuitem" type="button" className={`${item} w-full text-left`} onClick={() => { setOpen(false); void installPrompt.install() }}>
              <Download aria-hidden="true" /> App installieren
            </button>
          )}
          <button role="menuitem" type="button" className={`${item} w-full text-left`} onClick={() => { setOpen(false); logout() }}>
            <LogOut aria-hidden="true" /> Abmelden
          </button>
        </div>
      )}
    </div>
  )
}
