import { expect, test, type APIRequestContext, type Page } from '@playwright/test'
import { randomUUID } from 'node:crypto'
import { createActivatedUser, signIn } from './support/users'

/**
 * Kamera am Board: Die App wird durch direkte API-Aufrufe ersetzt, alles andere läuft über die Oberfläche.
 * Koppeln → Darts erkennen → korrigieren → ziehen → fehlenden Dart nachtragen.
 */

class FakeCamera {
  private round = randomUUID()
  private constructor(private readonly request: APIRequestContext, private readonly token: string) {}

  static async claim(request: APIRequestContext, code: string) {
    const claim = await request.post('/api/Sensor/Claim', { data: { code, name: 'Testkamera' } })
    expect(claim.status()).toBe(201)
    const auth = await request.post('/api/Sensor/Token', { data: { sensorToken: (await claim.json()).sensorToken } })
    expect(auth.status()).toBe(200)
    return new FakeCamera(request, (await auth.json()).accessToken)
  }

  private async post(path: string, data: object) {
    const res = await this.request.post(`/api/${path}`, { data, headers: { Authorization: `Bearer ${this.token}` } })
    expect(res.ok(), `${path}: ${res.status()}`).toBe(true)
    return res
  }

  heartbeat = () => this.post('Sensor/Heartbeat', { state: 'Running' })

  async dart(segment: number, multiplier: number, isEstimated = false) {
    const res = await this.post('Detection/Dart', { throwId: randomUUID(), roundId: this.round, segment, multiplier, isEstimated, ageMs: 900 })
    return (await res.json()).outcome as string
  }

  async pull() {
    await this.post('Detection/RoundEnd', { roundId: this.round })
    this.round = randomUUID()
  }
}

async function sensorCode(board: Page) {
  const link = board.getByText(/\/sensor\?code=/)
  await expect(link).toBeVisible()
  return new URL((await link.textContent())!.trim()).searchParams.get('code')!
}

test('Kamera koppeln, Darts zählen, vor dem Ziehen korrigieren und fehlenden Dart nachtragen', async ({ page: board, request }) => {
  const owner = await createActivatedUser(request, 'cown')
  await signIn(board, owner)
  await board.goto('/board/setup')
  await board.getByLabel('Name des Geräts').fill('Kamera-Board')
  await board.getByRole('button', { name: 'Als Eingabegerät einrichten' }).click()
  await expect(board).toHaveURL(/\/board$/)

  // 1. Koppeln
  await board.getByRole('button', { name: 'Kamera koppeln' }).click()
  const camera = await FakeCamera.claim(request, await sensorCode(board))
  await camera.heartbeat()
  await expect(board.getByText('Testkamera')).toBeVisible()
  await expect(board.getByText('Erkennt Darts')).toBeVisible({ timeout: 15_000 })

  // 2. Spiel: zwei Gäste, 301 Straight Out
  for (const name of ['Tom', 'Ben']) {
    await board.getByRole('button', { name: /^Gast$/ }).click()
    await board.getByRole('textbox', { name: /Name Gast/ }).last().fill(name)
  }
  await board.getByRole('radiogroup', { name: 'Startpunkte' }).getByRole('radio', { name: '301', exact: true }).click()
  await board.getByRole('radiogroup', { name: 'Check-out' }).getByRole('radio', { name: 'Straight Out', exact: true }).click()
  const active = board.waitForResponse((r) => r.url().includes('/api/Detection/ActiveGame') && r.ok())
  await board.getByRole('button', { name: 'X01 starten' }).click()
  await expect(board).toHaveURL(/\/game\/\d+$/)
  await active
  const slots = board.getByRole('group', { name: 'Aufnahme der Kamera' })

  // 3. Drei Darts, einer geschätzt; der überzählige vierte zählt nicht für Ben
  expect(await camera.dart(20, 3)).toBe('Counted')
  expect(await camera.dart(1, 1, true)).toBe('Counted')
  expect(await camera.dart(20, 1)).toBe('Counted')
  expect(await camera.dart(20, 3)).toBe('Extra')
  await expect(slots.getByRole('button')).toHaveCount(4)
  await expect(board.getByText('220', { exact: true }).first()).toBeVisible()

  // 4. Geschätzten Dart korrigieren: S1 → T20 (301 − 60 − 60 − 20)
  await slots.getByRole('button', { name: /geschätzt/ }).click()
  await board.getByRole('radio', { name: 'Triple' }).click()
  await board.getByRole('button', { name: '20', exact: true }).click()
  await expect(board.getByText('161', { exact: true }).first()).toBeVisible()

  // 5. Ziehen bestätigt: normale Eingabe ist zurück, Undo gesperrt
  await camera.pull()
  await expect(slots).toHaveCount(0)
  await expect(board.getByRole('button', { name: 'Rückgängig' })).toBeDisabled()

  // 6. Ben: nur zwei Darts erkannt → Nachfrage
  await camera.dart(20, 1)
  await camera.dart(5, 1)
  await camera.pull()
  await expect(board.getByText('Ein Dart fehlt')).toBeVisible()
  await board.getByRole('button', { name: 'Daneben' }).click()
  await expect(board.getByText(/Ein Dart fehlt/)).toHaveCount(0)
  await expect(board.getByText('276', { exact: true }).first()).toBeVisible()
})
