import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

export const MIN_PASSWORD_LENGTH = 8

export function passwordsValid(password: string, confirm: string) {
  return password.length >= MIN_PASSWORD_LENGTH && password === confirm
}

interface PasswordFieldsProps {
  password: string
  confirm: string
  onPasswordChange: (value: string) => void
  onConfirmChange: (value: string) => void
  idPrefix?: string
  label?: string
}

/** Neues Passwort + Wiederholung mit Prüfung direkt beim Tippen. */
export function PasswordFields({ password, confirm, onPasswordChange, onConfirmChange, idPrefix = 'new', label = 'Neues Passwort' }: PasswordFieldsProps) {
  const tooShort = password.length > 0 && password.length < MIN_PASSWORD_LENGTH
  const mismatch = confirm.length > 0 && confirm !== password

  return (
    <>
      <div className="flex flex-col gap-1.5">
        <Label htmlFor={`${idPrefix}-password`}>{label}</Label>
        <Input id={`${idPrefix}-password`} type="password" autoComplete="new-password" required minLength={MIN_PASSWORD_LENGTH}
          value={password} aria-invalid={tooShort} aria-describedby={`${idPrefix}-password-hint`} onChange={(e) => onPasswordChange(e.target.value)} />
        <p id={`${idPrefix}-password-hint`} className={tooShort ? 'text-sm text-destructive' : 'text-sm text-subtle-foreground'}>
          Mindestens {MIN_PASSWORD_LENGTH} Zeichen.
        </p>
      </div>
      <div className="flex flex-col gap-1.5">
        <Label htmlFor={`${idPrefix}-confirm`}>Passwort wiederholen</Label>
        <Input id={`${idPrefix}-confirm`} type="password" autoComplete="new-password" required
          value={confirm} aria-invalid={mismatch} onChange={(e) => onConfirmChange(e.target.value)} />
        {mismatch && <p className="text-sm text-destructive">Die Passwörter stimmen nicht überein.</p>}
      </div>
    </>
  )
}
