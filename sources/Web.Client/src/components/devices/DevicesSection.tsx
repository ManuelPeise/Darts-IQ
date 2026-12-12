import { useState } from 'react'
import { Link } from 'react-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Ban, Check, MonitorSmartphone, Pencil, Plus, Trash2, Unplug, X } from 'lucide-react'
import { errorMessage } from '@/api/client'
import { deviceApi, deviceKeys } from '@/api/devices'
import type { InputDeviceDto } from '@/api/types'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'

function formatSeen(iso: string | null) {
  if (!iso) return 'noch nie aktiv'
  return `zuletzt aktiv ${new Date(iso).toLocaleString('de-DE', { dateStyle: 'short', timeStyle: 'short' })}`
}

/** Profil: eigene Eingabegeräte verwalten und eigene Verbindungen zu Boards trennen. */
export function DevicesSection() {
  const queryClient = useQueryClient()
  const devices = useQuery({ queryKey: deviceKeys.mine, queryFn: deviceApi.mine })
  const sessions = useQuery({ queryKey: deviceKeys.sessions, queryFn: deviceApi.mySessions })
  const invalidate = () => queryClient.invalidateQueries({ queryKey: deviceKeys.all })

  const leave = useMutation({ mutationFn: deviceApi.leave, onSuccess: invalidate })

  return (
    <Card className="flex flex-col gap-4">
      <div>
        <h2 className="heading text-xl">Eingabegeräte</h2>
        <p className="text-sm text-muted-foreground">Ein Tablet am Board, an dem sich Spieler per QR-Code verbinden.</p>
      </div>

      {sessions.data && sessions.data.length > 0 && (
        <ul className="flex flex-col gap-2" aria-label="Meine Verbindungen">
          {sessions.data.map((s) => (
            <li key={s.deviceId} className="flex items-center gap-3 rounded-lg border border-success/40 bg-surface-2 p-2 pl-3">
              <Unplug className="size-5 shrink-0 text-success" aria-hidden="true" />
              <p className="min-w-0 flex-1 truncate text-sm">Verbunden mit <span className="font-semibold">{s.deviceName}</span></p>
              <Button variant="outline" onClick={() => leave.mutate(s.deviceId)} disabled={leave.isPending}>Trennen</Button>
            </li>
          ))}
        </ul>
      )}

      {devices.error && <p role="alert" className="text-sm text-destructive">{errorMessage(devices.error)}</p>}
      {devices.data?.length === 0 && <p className="text-sm text-muted-foreground">Du hast noch kein Eingabegerät eingerichtet.</p>}
      <ul className="flex flex-col gap-2">
        {devices.data?.map((d) => <DeviceRow key={d.deviceId} device={d} onChanged={invalidate} />)}
      </ul>

      <div className="flex flex-col gap-1.5">
        <Button asChild variant="secondary" className="self-start">
          <Link to="/board/setup"><Plus aria-hidden="true" />Dieses Gerät als Board einrichten</Link>
        </Button>
        <p className="text-xs text-muted-foreground">Öffne die Einstellungen auf dem Tablet am Board, angemeldet mit deinem Konto. Handys verbinden sich danach per QR-Code am Board.</p>
      </div>
    </Card>
  )
}

function DeviceRow({ device, onChanged }: { device: InputDeviceDto; onChanged: () => void }) {
  const [editing, setEditing] = useState(false)
  const [name, setName] = useState(device.name)
  const [confirmDelete, setConfirmDelete] = useState(false)

  const rename = useMutation({
    mutationFn: () => deviceApi.rename(device.deviceId, name.trim()),
    onSuccess: () => {
      setEditing(false)
      onChanged()
    },
  })
  const toggleBlock = useMutation({
    mutationFn: () => (device.isBlocked ? deviceApi.unblock(device.deviceId) : deviceApi.block(device.deviceId)),
    onSuccess: onChanged,
  })
  const remove = useMutation({ mutationFn: () => deviceApi.remove(device.deviceId), onSuccess: onChanged })
  const error = rename.error ?? toggleBlock.error ?? remove.error

  return (
    <li className="flex flex-col gap-2 rounded-lg bg-surface-2 p-3">
      <div className="flex items-center gap-3">
        <MonitorSmartphone className="size-5 shrink-0 text-muted-foreground" aria-hidden="true" />
        {editing ? (
          <form className="flex min-w-0 flex-1 items-center gap-1" onSubmit={(e) => { e.preventDefault(); rename.mutate() }}>
            <Input aria-label="Gerätename" value={name} minLength={2} maxLength={50} onChange={(e) => setName(e.target.value)} className="h-10 bg-surface" autoFocus />
            <Button type="submit" variant="ghost" size="icon" aria-label="Namen speichern" disabled={rename.isPending || name.trim().length < 2}><Check /></Button>
            <Button type="button" variant="ghost" size="icon" aria-label="Abbrechen" onClick={() => { setEditing(false); setName(device.name) }}><X /></Button>
          </form>
        ) : (
          <div className="min-w-0 flex-1">
            <p className="truncate font-semibold">
              {device.name}
              {device.isBlocked && <span className="ml-2 rounded-sm bg-accent-red/20 px-1.5 py-0.5 text-xs font-semibold text-accent-red">gesperrt</span>}
            </p>
            <p className="truncate text-xs text-muted-foreground">
              {formatSeen(device.lastSeenAt)}{device.activePlayers > 0 && ` · ${device.activePlayers} verbunden`}
            </p>
          </div>
        )}
        {!editing && (
          <Button variant="ghost" size="icon" aria-label={`${device.name} umbenennen`} onClick={() => setEditing(true)}><Pencil /></Button>
        )}
      </div>
      {!editing && (
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" onClick={() => toggleBlock.mutate()} disabled={toggleBlock.isPending}>
            {device.isBlocked ? <><Check aria-hidden="true" />Entsperren</> : <><Ban aria-hidden="true" />Sperren</>}
          </Button>
          {confirmDelete ? (
            <>
              <Button variant="primary" onClick={() => remove.mutate()} disabled={remove.isPending}>Endgültig löschen</Button>
              <Button variant="ghost" onClick={() => setConfirmDelete(false)}>Abbrechen</Button>
            </>
          ) : (
            <Button variant="ghost" onClick={() => setConfirmDelete(true)}><Trash2 aria-hidden="true" />Löschen</Button>
          )}
        </div>
      )}
      {error && <p role="alert" className="text-sm text-destructive">{errorMessage(error)}</p>}
    </li>
  )
}
