import { expect, test, type Browser, type Page } from '@playwright/test'
import { darts } from './support/game'
import { createActivatedUser, signIn, type TestUser } from './support/users'

/**
 * Zweiter Spieler in eigenem Browser-Kontext (eigenes "Gerät") – mit denselben Geräte-Einstellungen wie das Projekt
 * (Handy/Desktop). Den Trace zeichnet Playwright für zusätzliche Kontexte automatisch auf (trace: 'retain-on-failure').
 */
async function playerPage(browser: Browser, user: TestUser): Promise<Page> {
  const { baseURL, viewport, userAgent, deviceScaleFactor, isMobile, hasTouch, locale, timezoneId } = test.info().project.use
  const context = await browser.newContext({ baseURL, viewport, userAgent, deviceScaleFactor, isMobile, hasTouch, locale, timezoneId })
  const page = await context.newPage()
  await signIn(page, user)
  return page
}

async function closePlayer(page: Page) {
  await page.context().close()
}

async function invite(host: Page, username: string, x01 = true) {
  await host.goto('/play')
  if (x01) {
    await host.getByRole('radiogroup', { name: 'Startpunkte' }).getByRole('radio', { name: '301', exact: true }).click()
    await host.getByRole('radiogroup', { name: 'Check-out' }).getByRole('radio', { name: 'Straight Out', exact: true }).click()
  }
  await host.getByRole('radiogroup', { name: 'Wer beginnt' }).getByRole('radio', { name: 'Ich', exact: true }).click()
  await host.getByLabel('Mitspieler einladen').fill(username)
  await host.getByRole('button', { name: 'Einladen' }).click()
  await expect(host.getByText(`Eingeladen: ${username}`)).toBeVisible()
}

test('Einladen, annehmen und abwechselnd live spielen – jeder nur seine eigenen Darts', async ({ page: host, request, browser }) => {
  const a = await createActivatedUser(request, 'ona')
  const b = await createActivatedUser(request, 'onb')
  await signIn(host, a)
  const guest = await playerPage(browser, b)

  await invite(host, b.username)

  // B sieht die Einladung live (ohne Neuladen) auf der Übersicht und nimmt auf /play an.
  await guest.goto('/')
  await expect(guest.getByRole('link', { name: '1 Einladung wartet' })).toBeVisible()
  await guest.getByRole('link', { name: '1 Einladung wartet' }).click()
  await guest.getByRole('button', { name: `Einladung von ${a.username} annehmen` }).click()

  // Beide landen automatisch im selben Spiel.
  await expect(guest).toHaveURL(/\/game\/\d+$/, { timeout: 20_000 })
  await expect(host).toHaveURL(guest.url(), { timeout: 20_000 })

  // A ist am Zug, B wartet.
  await expect(guest.getByText(`${a.username} ist am Zug`)).toBeVisible()
  await darts(host, 'T20', 'T20', 'T20')

  // B sieht die 180 live und ist jetzt dran; A wartet.
  await expect(guest.getByText(/Letzte Aufnahme: .*180/)).toBeVisible()
  await expect(host.getByText(`${b.username} ist am Zug`)).toBeVisible()
  await darts(guest, 'Miss', 'Miss', 'Miss')

  // A checkt aus (301 Straight Out: 121), B sieht den Leg-Wechsel live.
  await darts(host, 'T20', 'T20', '1')
  await expect(guest.getByText('Leg 2 · First to 3')).toBeVisible()

  await closePlayer(guest)
})

test('Aufgeben: der Gegner gewinnt, beide sehen das Ergebnis', async ({ page: host, request, browser }) => {
  const a = await createActivatedUser(request, 'ffa')
  const b = await createActivatedUser(request, 'ffb')
  await signIn(host, a)
  const guest = await playerPage(browser, b)

  await invite(host, b.username)
  await guest.goto('/play')
  await guest.getByRole('button', { name: `Einladung von ${a.username} annehmen` }).click()
  await expect(guest).toHaveURL(/\/game\/\d+$/, { timeout: 20_000 })

  await guest.getByRole('button', { name: 'Aufgeben' }).click()
  await guest.getByRole('alertdialog', { name: 'Spiel aufgeben' }).getByRole('button', { name: 'Aufgeben' }).click()

  await expect(guest.getByText(`${a.username} gewinnt`)).toBeVisible()
  await expect(host.getByText(`${a.username} gewinnt`)).toBeVisible()
  await expect(host.getByText('Der Gegner hat aufgegeben.')).toBeVisible()

  await closePlayer(guest)
})

test('Änderung während des Ladens geht nicht verloren', async ({ page: host, request, browser }) => {
  const a = await createActivatedUser(request, 'rca')
  const b = await createActivatedUser(request, 'rcb')
  await signIn(host, a)
  const guest = await playerPage(browser, b)

  // Der erste Spielstand des Gastgebers stammt von vor dem Aufgeben, kommt aber erst danach an.
  let release = () => {}
  const forfeited = new Promise<void>((resolve) => { release = resolve })
  let first = true
  await host.route('**/api/Game/State/*', async (route) => {
    if (!first) return route.continue()
    first = false
    const response = await route.fetch()
    await forfeited
    await route.fulfill({ response }).catch(() => undefined) // Anfrage evtl. schon durch eine neuere ersetzt
  })

  await invite(host, b.username)
  await guest.goto('/play')
  await guest.getByRole('button', { name: `Einladung von ${a.username} annehmen` }).click()
  await expect(guest).toHaveURL(/\/game\/\d+$/, { timeout: 20_000 })
  await expect(host).toHaveURL(guest.url(), { timeout: 20_000 })

  await guest.getByRole('button', { name: 'Aufgeben' }).click()
  await guest.getByRole('alertdialog', { name: 'Spiel aufgeben' }).getByRole('button', { name: 'Aufgeben' }).click()
  await expect(guest.getByText(`${a.username} gewinnt`)).toBeVisible()
  release()

  await expect(host.getByText(`${a.username} gewinnt`)).toBeVisible()
  await closePlayer(guest)
})

test('Lobby: öffentliches Spiel ausschreiben und beitreten', async ({ page: host, request, browser }) => {
  const a = await createActivatedUser(request, 'lba')
  const b = await createActivatedUser(request, 'lbb')
  await signIn(host, a)
  const guest = await playerPage(browser, b)

  await host.goto('/play')
  await host.getByRole('radiogroup', { name: 'Spielmodus' }).getByRole('radio', { name: 'Cricket' }).click()
  await host.getByRole('switch', { name: 'In die Lobby stellen' }).click()
  await host.getByRole('button', { name: 'In die Lobby stellen' }).click()
  await expect(host.getByText('Offen in der Lobby')).toBeVisible()

  await guest.goto('/play')
  await guest.getByRole('button', { name: `Spiel von ${a.username} beitreten` }).click()

  await expect(guest).toHaveURL(/\/game\/\d+$/, { timeout: 20_000 })
  await expect(host).toHaveURL(guest.url(), { timeout: 20_000 })
  await expect(host.getByRole('table')).toBeVisible() // Cricket-Tafel

  await closePlayer(guest)
})

test('Fremde Darts per API werden abgelehnt', async ({ page: host, request, browser }) => {
  const a = await createActivatedUser(request, 'apa')
  const b = await createActivatedUser(request, 'apb')
  await signIn(host, a)
  const guest = await playerPage(browser, b)

  await invite(host, b.username)
  await guest.goto('/play')
  await guest.getByRole('button', { name: `Einladung von ${a.username} annehmen` }).click()
  await expect(guest).toHaveURL(/\/game\/\d+$/, { timeout: 20_000 })
  const gameId = Number(guest.url().split('/').pop())

  // B versucht, für A (am Zug) einen Dart einzugeben.
  const login = await guest.request.post('/api/Auth/Login', { data: { usernameOrEmail: b.username, password: b.password } })
  const { accessToken } = (await login.json()) as { accessToken: string }
  const headers = { Authorization: `Bearer ${accessToken}` }
  const state = await (await guest.request.get(`/api/Game/State/${gameId}`, { headers })).json()
  const hostParticipant = state.participants.find((p: { name: string }) => p.name === a.username)

  const res = await guest.request.post(`/api/Game/Throw/${gameId}`, {
    headers,
    data: { throwId: crypto.randomUUID(), participantId: hostParticipant.id, expectedVersion: state.version, segment: 20, multiplier: 3 },
  })
  expect(res.status()).toBe(403)

  await closePlayer(guest)
})
