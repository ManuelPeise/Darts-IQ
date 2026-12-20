import { useMutation } from '@tanstack/react-query'
import { cameraApi } from '@/api/camera'
import { Button } from '@/components/ui/button'
import { errorMessage } from '@/api/client'

/** So lange braucht die Kamera höchstens für ein neues Bild der leeren Scheibe; danach ist ein neuer Versuch möglich. */
const CHECK_MS = 6000

/** Hilft der Kamera weiter, wenn sie nach dem Ziehen nicht merkt, dass die Scheibe leer ist. */
export function EmptyBoardButton({ onError }: { onError: (message: string) => void }) {
  const report = useMutation({
    mutationFn: async () => {
      await cameraApi.emptyBoard()
      await new Promise((resolve) => setTimeout(resolve, CHECK_MS))
    },
    onError: (err) => onError(errorMessage(err)),
  })
  return (
    <Button variant="outline" className="h-9 px-4 text-sm" disabled={report.isPending} onClick={() => report.mutate()}>
      {report.isPending ? 'Wird geprüft – bitte nicht werfen' : 'Scheibe ist leer'}
    </Button>
  )
}
