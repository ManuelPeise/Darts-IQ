import type { ReactNode } from 'react'
import { LogoMark } from '@/components/Logo'

/** Rahmen für Login/Registrierung: Logo oben, Inhalt mittig, mobil zuerst. */
export function AuthShell({ title, subtitle, children }: { title: string; subtitle?: string; children?: ReactNode }) {
  return (
    <main className="mx-auto flex min-h-full w-full max-w-sm flex-col justify-center gap-8 px-5 py-10">
      <div className="flex items-center gap-3">
        <LogoMark className="size-10" />
        <span className="font-display text-2xl font-bold tracking-tight">Darts-IQ</span>
      </div>
      <div>
        <h1 className="font-display text-3xl font-bold tracking-tight">{title}</h1>
        {subtitle && <p className="mt-2 text-muted-foreground">{subtitle}</p>}
      </div>
      {children}
    </main>
  )
}
