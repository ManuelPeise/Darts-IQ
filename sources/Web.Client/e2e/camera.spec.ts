import { expect, test, type APIRequestContext, type Page } from '@playwright/test'
import { randomUUID } from 'node:crypto'
import { darts } from './support/game'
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

  heartbeat = async (state = 'Running') => (await this.post('Sensor/Heartbeat', { state })).json()

  private game: number | undefined
  private cursor = 0

  /** Wie die App: wartet, bis die Ansagen da sind (höchstens 20 s je Abruf). */
  async announcements(): Promise<string[]> {
    const query = this.game === undefined ? '' : `?gameId=${this.game}&after=${this.cursor}`
    const res = await this.request.get(`/api/Sensor/Announcements${query}`, { headers: { Authorization: `Bearer ${this.token}` }, timeout: 30_000 })
    expect(res.ok()).toBe(true)
    const body = await res.json()
    this.game = body.gameId
    this.cursor = body.cursor
    return body.items.map((i: { text: string }) => i.text)
  }

  async dart(segment: number, multiplier: number, isEstimated = false, position?: { positionXMm: number; positionYMm: number }) {
    const res = await this.post('Detection/Dart', { throwId: randomUUID(), roundId: this.round, segment, multiplier, isEstimated, ageMs: 900, ...position })
    return (await res.json()).outcome as string
  }

  async pull() {
    await this.post('Detection/RoundEnd', { roundId: this.round })
    this.round = randomUUID()
  }
}

/** Punkt auf der Scheibe im Spiel als Bildschirmkoordinate (mm, y nach oben). */
async function boardPoint(page: Page, x: number, y: number) {
  const box = (await page.getByRole('group', { name: 'Dartscheibe mit den Darts der Aufnahme' }).boundingBox())!
  return { x: box.x + box.width * ((x + 200) / 400), y: box.y + box.height * ((200 - y) / 400) }
}

async function sensorCode(board: Page) {
  const link = board.getByText(/\/sensor\?code=/)
  await expect(link).toBeVisible()
  return new URL((await link.textContent())!.trim()).searchParams.get('code')!
}

/** Sprachausgabe durch ein Protokoll ersetzen: Jeder gesprochene Text landet in window.spoken. */
async function recordSpeech(page: Page) {
  await page.addInitScript(() => {
    const spoken: string[] = []
    Object.assign(window, { spoken })
    window.speechSynthesis.speak = (u: SpeechSynthesisUtterance) => {
      spoken.push(u.text)
      setTimeout(() => u.onend?.(new Event('end') as SpeechSynthesisEvent), 5)
    }
  })
}
const spoken = (page: Page) => page.evaluate(() => (window as unknown as { spoken: string[] }).spoken)

test('Kamera koppeln, Darts zählen, vor dem Ziehen korrigieren und fehlenden Dart nachtragen', async ({ page: board, request }) => {
  await recordSpeech(board)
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
  await board.getByRole('radiogroup', { name: 'Darts zählen' }).getByRole('radio', { name: 'Kamera' }).click()
  const active = board.waitForResponse((r) => r.url().includes('/api/Detection/ActiveGame') && r.ok())
  await board.getByRole('button', { name: 'X01 starten' }).click()
  await expect(board).toHaveURL(/\/game\/\d+$/)
  await active
  expect(await camera.announcements()).toEqual(['Game On!', 'Tom, throw first!', 'Tom, you require 301.'])
  const slots = board.getByRole('group', { name: 'Aufnahme der Kamera' })

  // 3. Drei Darts, einer geschätzt; der überzählige vierte zählt nicht für Ben
  expect(await camera.dart(20, 3)).toBe('Counted')
  expect(await camera.dart(1, 1, true, { positionXMm: 41, positionYMm: 128 })).toBe('Counted')
  expect(await camera.dart(20, 1)).toBe('Counted')
  expect(await camera.dart(20, 3)).toBe('Extra')
  await expect(slots.getByRole('button')).toHaveCount(4)
  await expect(board.getByText('220', { exact: true }).first()).toBeVisible()

  // 4. Geschätzten Dart (gelb) auf der Scheibe verschieben: S1 → T20 (301 − 60 − 60 − 20)
  await expect(board.getByRole('button', { name: 'Dart 2: S1, unsicher' })).toBeVisible()
  const from = await boardPoint(board, 41, 128)
  const to = await boardPoint(board, 0, 103)
  await board.mouse.move(from.x, from.y)
  await board.mouse.down()
  await board.mouse.move((from.x + to.x) / 2, (from.y + to.y) / 2)
  await board.mouse.move(to.x, to.y)
  await board.mouse.up()
  await expect(board.getByRole('button', { name: 'Dart 2: T20, sicher' })).toBeVisible()
  await expect(board.getByText('161', { exact: true }).first()).toBeVisible()

  // 5. Ziehen bestätigt: normale Eingabe ist zurück, Undo gesperrt
  const waiting = camera.announcements()
  await camera.pull()
  expect(await waiting).toEqual(['One hundred and forty', 'Ben, you require 301.'])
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
  expect(await camera.announcements()).toEqual(['Twenty-five', 'Tom, you require 161.'])

  // 7. Die Kamera erkennt die leere Scheibe nicht: Das Board hilft ihr weiter
  await camera.heartbeat('WaitingForEmpty')
  const empty = board.waitForResponse((r) => r.url().includes('/api/Sensor/EmptyBoard') && r.ok())
  await board.getByRole('button', { name: 'Scheibe ist leer' }).click()
  await empty
  expect((await camera.heartbeat()).emptyBoardRequest).toBeTruthy()
  await expect(board.getByRole('button', { name: 'Scheibe ist leer' })).toHaveCount(0)

  // 8. Im Kamera-Spiel hat der Browser nichts gesagt
  expect(await spoken(board)).toEqual([])
})

test('Handeingabe: nur der Browser sagt an, jede Ansage genau einmal', async ({ page: board, request }) => {
  await recordSpeech(board)
  const owner = await createActivatedUser(request, 'call')
  await signIn(board, owner)
  await board.goto('/board/setup')
  await board.getByLabel('Name des Geräts').fill('Caller-Board')
  await board.getByRole('button', { name: 'Als Eingabegerät einrichten' }).click()
  await expect(board).toHaveURL(/\/board$/)
  for (const name of ['Tom', 'Ben']) {
    await board.getByRole('button', { name: /^Gast$/ }).click()
    await board.getByRole('textbox', { name: /Name Gast/ }).last().fill(name)
  }
  await board.getByRole('radiogroup', { name: 'Startpunkte' }).getByRole('radio', { name: '301', exact: true }).click()
  await board.getByRole('button', { name: 'X01 starten' }).click()
  await expect.poll(() => spoken(board)).toEqual(['Game On!', 'Tom, throw first!', 'Tom, you require 301.'])

  await darts(board, 'T20', 'S20', 'S1')
  await expect.poll(async () => (await spoken(board)).slice(3)).toEqual(['Eighty-one', 'Ben, you require 301.'])

  // Neu laden wiederholt nichts
  await board.reload()
  await expect(board.getByText('220', { exact: true }).first()).toBeVisible()
  await board.waitForTimeout(1_000)
  expect(await spoken(board)).toEqual([])
})

test('Kamera-Spiel mit dem eigenen Konto aus der Web-App starten', async ({ page, request }) => {
  const owner = await createActivatedUser(request, 'cweb')
  await signIn(page, owner)
  await page.goto('/board/setup')
  await page.getByLabel('Name des Geräts').fill('Web-Board')
  await page.getByRole('button', { name: 'Als Eingabegerät einrichten' }).click()
  await page.getByRole('button', { name: 'Kamera koppeln' }).click()
  const camera = await FakeCamera.claim(request, await sensorCode(page))
  await camera.heartbeat()
  await expect(page.getByText('Testkamera')).toBeVisible()

  // Zurück in die Web-App und mit dem Konto anmelden
  await page.getByRole('button', { name: 'Zur Web-App' }).click()
  await page.goto('/login')
  await page.getByLabel('Benutzername oder E-Mail').fill(owner.username)
  await page.getByLabel('Passwort').fill(owner.password)
  await page.getByRole('button', { name: 'Anmelden', exact: true }).click()
  await expect(page.getByRole('button', { name: 'Benutzermenü' })).toBeVisible()
  await page.goto('/training')
  await page.getByRole('radiogroup', { name: 'Darts zählen' }).getByRole('radio', { name: 'Kamera' }).click()
  const active = page.waitForResponse((r) => r.url().includes('/api/Detection/ActiveGame') && r.ok())
  await page.getByRole('button', { name: 'X01 starten' }).click()

  // Das Board übernimmt, die Kamera zählt für das eigene Konto
  await expect(page).toHaveURL(/\/game\/\d+$/)
  await active
  expect(await camera.dart(20, 3)).toBe('Counted')
  await expect(page.getByText('441', { exact: true }).first()).toBeVisible()
})
