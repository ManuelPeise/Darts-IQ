import { useMutation, useQuery } from '@tanstack/react-query'
import { Link, useNavigate } from 'react-router'
import { errorMessage } from '@/api/client'
import { leftBoardCamera, leftBoardKeys, openLeftBoardWithMe } from '@/api/leftBoard'
import { useDevice } from '@/auth/useDevice'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'

/**
 * Mehrere Spieler mit Konto an einem Gerät: Das geht nur im Board-Modus (docs/play-concept.md).
 * Wer hier angemeldet ist, kommt gleich mit in die Aufstellung; die anderen verbinden sich am Board.
 */
export function BoardMatchCard() {
  const { left } = useDevice()
  const navigate = useNavigate()
  const camera = useQuery({
    queryKey: leftBoardKeys.camera(left?.deviceId ?? 0),
    queryFn: () => leftBoardCamera(left!),
    enabled: !!left,
    refetchInterval: 10_000,
  })

  const open = useMutation({
    mutationFn: () => openLeftBoardWithMe(left!),
    onSuccess: () => navigate('/board', { replace: true }),
  })

  const cameraText = camera.data?.isPaired
    ? camera.data.isOnline ? 'Die Kamera ist verbunden und kann mitzählen.' : 'Die Kamera ist gekoppelt, aber gerade nicht verbunden.'
    : 'Für die automatische Erkennung koppelst du am Board noch die Kamera.'

  const steps = [
    left ? `Du wirst mit dem Board „${left.name}“ verbunden.` : 'Dieses Gerät wird einmalig als Board eingerichtet.',
    'Die anderen verbinden sich dort per QR-Code oder über „Ohne Handy anmelden“.',
    'Ihr wählt das Spiel und ob die Kamera zählt oder ihr von Hand eingebt.',
  ]

  return (
    <Card className="flex flex-col gap-5">
      <div>
        <h2 className="heading text-xl">Zusammen an einem Board</h2>
        <p className="mt-1 text-muted-foreground">
          Jeder spielt mit seinem eigenen Konto, gezählt wird an diesem Gerät. Die Darts zählen für alle in die Statistik.
        </p>
      </div>
      <ol className="flex flex-col gap-3">
        {steps.map((text, i) => (
          <li key={text} className="flex items-start gap-3">
            <span className="grid size-7 shrink-0 place-items-center rounded-full bg-surface-3 font-display text-sm font-bold" aria-hidden="true">{i + 1}</span>
            <span className="pt-0.5">{text}</span>
          </li>
        ))}
      </ol>
      {left && camera.data && <p className="text-sm text-muted-foreground">{cameraText}</p>}
      {open.error && <p role="alert" className="text-sm text-destructive">{errorMessage(open.error)}</p>}
      <div className="flex flex-col gap-2 md:items-end">
        {left ? (
          <Button size="lg" className="md:px-10" onClick={() => open.mutate()} disabled={open.isPending}>
            {open.isPending ? 'Verbindet …' : 'Board öffnen und mitspielen'}
          </Button>
        ) : (
          <Button asChild size="lg" className="md:px-10"><Link to="/board/setup?mitspielen=1">Board einrichten und mitspielen</Link></Button>
        )}
        <p className="text-sm text-muted-foreground">Du wirst dabei in der Web-App auf diesem Gerät abgemeldet.</p>
      </div>
    </Card>
  )
}
