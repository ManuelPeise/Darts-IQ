import { AuthShell } from '@/components/AuthShell'

/** Ziel des QR-Codes „Kamera koppeln“, falls ihn jemand mit der normalen Kamera-App scannt. */
export function SensorPage() {
  return (
    <AuthShell title="Kamera koppeln" subtitle="Dieser QR-Code gehört in die App DartMetrics-Vision.">
      <p className="text-muted-foreground">Öffne DartMetrics-Vision auf dem Handy, das die Scheibe filmt, und scanne den Code am Board dort noch einmal.</p>
    </AuthShell>
  )
}
