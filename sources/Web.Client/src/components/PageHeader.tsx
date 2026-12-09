import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { ChevronLeft } from 'lucide-react'
import { Button } from '@/components/ui/button'

/** Kopfzeile für Unterseiten: Zurück-Knopf, Titel, optionale Aktion rechts. */
export function PageHeader({ title, back = '/', action }: { title: string; back?: string; action?: ReactNode }) {
  return (
    <header className="flex items-center gap-3">
      <Button asChild variant="outline" size="icon" aria-label="Zurück">
        <Link to={back}><ChevronLeft /></Link>
      </Button>
      <h1 className="flex-1 truncate font-display text-2xl font-bold tracking-tight">{title}</h1>
      {action}
    </header>
  )
}
