import { Link } from 'react-router'
import { Target } from 'lucide-react'
import { useDevice } from '@/auth/useDevice'
import { LogoMark, Wordmark } from '@/components/Logo'
import { Button } from '@/components/ui/button'

const FEATURES = [
  { title: 'Statistiken', text: '3-Dart-Average, Doppelquote und Höchstwerte pro Spiel.', bar: 'bg-primary' },
  { title: 'Spiele', text: '301, 501, Cricket & Training – Wurf für Wurf erfasst.', bar: 'bg-accent-red' },
  { title: 'Fortschritt', text: 'Deine Entwicklung über Wochen und Monate im Blick.', bar: 'bg-success' },
]

/**
 * Startseite für nicht angemeldete Besucher.
 * Hintergrundbild: eigene Datei als public/hero.jpg ablegen (z. B. Foto von Darts) – ohne Datei bleibt der Verlauf.
 */
export function LandingPage() {
  const { left } = useDevice()
  return (
    <div className="relative min-h-full overflow-hidden bg-background">
      {/* Bild links, nach rechts in den Hintergrund auslaufend */}
      <div aria-hidden="true" className="absolute inset-0 bg-[url('/hero.jpg')] bg-cover bg-[position:30%_center] opacity-70" />
      <div aria-hidden="true" className="absolute inset-0 bg-[radial-gradient(ellipse_at_20%_40%,rgba(216,167,94,0.10),transparent_55%)]" />
      <div aria-hidden="true" className="absolute inset-0 bg-gradient-to-b from-background/80 via-background/70 to-background lg:bg-gradient-to-r lg:from-background/20 lg:via-background/75 lg:to-background" />

      <header className="relative z-10 page flex h-20 items-center gap-3">
        <Link to="/" className="flex items-center gap-2.5">
          <LogoMark className="size-11" />
          <Wordmark className="text-3xl" />
        </Link>
        <div className="ml-auto flex items-center gap-4">
          {left && <Button asChild variant="outline"><Link to="/board"><Target aria-hidden="true" /><span className="max-md:sr-only">Zum Board</span></Link></Button>}
          <Link to="/login" className="font-semibold hover:text-primary max-sm:hidden">Anmelden</Link>
          <Button asChild variant="outline"><Link to="/register">Registrieren</Link></Button>
        </div>
      </header>

      <main className="relative z-10 page grid min-h-[calc(100dvh-5rem)] grid-cols-1 items-center py-10 lg:grid-cols-2">
        <div className="hidden lg:block" />
        <div className="flex max-w-xl flex-col gap-6">
          <p className="eyebrow">Steel- & Softdart Statistiken</p>
          <h1 className="heading text-6xl leading-[0.95] sm:text-7xl xl:text-8xl">
            Jeder Wurf
            <br />
            <span className="text-primary">zählt.</span>
          </h1>
          <p className="text-lg leading-relaxed text-muted-foreground">
            Erfasse deine Spiele, verfolge Averages, Checkout-Quoten und Trefferbilder – und sieh schwarz auf weiß, wie du besser wirst.
          </p>
          <div className="flex flex-wrap gap-3">
            <Button asChild size="lg"><Link to="/register">Kostenlos registrieren</Link></Button>
            <Button asChild size="lg" variant="outline"><Link to="/login">Anmelden</Link></Button>
          </div>
          <div className="mt-4 grid grid-cols-1 gap-6 border-t border-border pt-8 sm:grid-cols-3">
            {FEATURES.map((f) => (
              <div key={f.title} className="flex flex-col gap-2">
                <span aria-hidden="true" className={`h-0.5 w-6 rounded-full ${f.bar}`} />
                <span className="heading text-xl">{f.title}</span>
                <span className="text-sm leading-relaxed text-muted-foreground">{f.text}</span>
              </div>
            ))}
          </div>
        </div>
      </main>
    </div>
  )
}
