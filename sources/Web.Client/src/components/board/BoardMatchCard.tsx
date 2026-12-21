import { useMutation, useQuery } from '@tanstack/react-query'
import { Link, useNavigate } from 'react-router'
import { ApiError, errorMessage } from '@/api/client'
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

  // Nach dem Löschen, Sperren oder einem Datenbank-Reset kennt der Browser ein Board, das die API ablehnt.
  const gone = !!left && camera.error instanceof ApiError && camera.error.status === 401
  const board = gone ? null : left

  const open = useMutation({
    mutationFn: () => openLeftBoardWithMe(left!),
    onSuccess: () => navigate('/board', { replace: true }),
  })

  const cameraText = camera.data?.isPaired
    ? camera.data.isOnline ? 'Die Kamera ist verbunden und kann mitzählen.' : 'Die Kamera ist gekoppelt, aber gerade nicht verbunden.'
    : 'Für die automatische Erkennung koppelst du am Board noch die Kamera.'

  const steps = [
    board ? `Du wirst mit dem Board „${board.name}“ verbunden.` : 'Dieses Gerät wird einmalig als Board eingerichtet.',
    'Deine Mitspieler melden sich dort mit ihrem Konto an oder scannen den QR-Code. Eine Einladung ist nicht nötig.',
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
      {gone && <p role="status" className="text-sm text-warning">Das Board „{left.name}“ aus diesem Browser ist gelöscht oder gesperrt. Richte das Gerät neu ein.</p>}
      {board && camera.data && <p className="text-sm text-muted-foreground">{cameraText}</p>}
      {open.error && <p role="alert" className="text-sm text-destructive">{errorMessage(open.error)}</p>}
      <div className="flex flex-col gap-2 md:items-end">
        {board ? (
          <Button size="lg" className="md:px-10" onClick={() => open.mutate()} disabled={open.isPending}>
            {open.isPending ? 'Verbindet …' : 'Board öffnen und mitspielen'}
          </Button>
        ) : (
          <Button asChild size="lg" className="md:px-10"><Link to="/board/setup?mitspielen=1">Board einrichten und mitspielen</Link></Button>
        )}
        <p className="text-sm text-muted-foreground">Du wirst dabei in der Web-App auf diesem Gerät abgemeldet.</p>
      </div>
      <p className="border-t pt-4 text-sm text-muted-foreground">
        Läuft das Board schon auf einem anderen Gerät? Dann brauchst du diese Seite nicht: Melde dich dort an oder scanne den QR-Code mit deinem Handy.
      </p>
    </Card>
  )
}
