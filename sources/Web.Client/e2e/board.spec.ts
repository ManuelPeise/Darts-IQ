import { expect, test, type Browser, type Page } from '@playwright/test'
import { darts } from './support/game'
import { createActivatedUser, signIn, type TestUser } from './support/users'

/**
 * Board-Modus (#26): Ein Mitglied richtet ein Eingabegerät ein, ein Spieler verbindet sich per Kopplungscode
 * vom „Handy“ (eigener Browser-Kontext), am Board wird gespielt und alle Darts werden dort eingegeben.
 * Danach meldet das Board den Spieler ab und der Besitzer sperrt das Gerät.
 */

async function otherDevice(browser: Browser, user: TestUser): Promise<Page> {
  const { baseURL, viewport, userAgent, deviceScaleFactor, isMobile, hasTouch, locale, timezoneId } = test.info().project.use
  const context = await browser.newContext({ baseURL, viewport, userAgent, deviceScaleFactor, isMobile, hasTouch, locale, timezoneId })
  const page = await context.newPage()
  await signIn(page, user)
  return page
}

/** Aktuellen Kopplungscode aus dem Link unter dem QR-Code lesen (Host egal – PUBLIC_URL kann gesetzt sein). */
async function pairingCode(board: Page): Promise<string> {
  const link = board.getByText(/\/pair\?code=/)
  await expect(link).toBeVisible()
  const url = new URL((await link.textContent())!.trim())
  return url.searchParams.get('code')!
}

/** Zweites Konto am Board verbinden, ohne Handy. */
async function signInAtBoard(board: Page, user: TestUser) {
  await board.getByRole('button', { name: 'Spieler mit Konto' }).click()
  await board.getByLabel('Benutzername oder E-Mail').fill(user.username)
  await board.getByLabel('Passwort').fill(user.password)
  await board.getByRole('button', { name: 'Verbinden', exact: true }).click()
  await expect(board.getByRole('button', { name: `${user.username} entfernen` })).toBeVisible()
}

test('Zwei Konten an einem Gerät: Einstieg über „Spielen“, beide bekommen ihre Statistik', async ({ page: board, request, browser }) => {
  const anna = await createActivatedUser(request, 'duoa')
  const ben = await createActivatedUser(request, 'duob')

  // 1. Noch kein Board: einrichten und gleich selbst mitspielen
  await signIn(board, anna)
  await board.goto('/play')
  await board.getByRole('radiogroup', { name: 'Gegner' }).getByRole('radio', { name: 'Am Board', exact: true }).click()
  await board.getByRole('link', { name: 'Board einrichten und mitspielen' }).click()
  await board.getByLabel('Name des Geräts').fill('Duo-Board')
  await board.getByRole('button', { name: 'Als Eingabegerät einrichten' }).click()
  await expect(board).toHaveURL(/\/board$/)
  await expect(board.getByRole('button', { name: `${anna.username} entfernen` })).toBeVisible()

  // 2. Board verlassen und aus der Web-App wieder öffnen: Das eigene Konto ist wieder dabei
  await board.getByRole('button', { name: `${anna.username} abmelden` }).click()
  await expect(board.getByText('Noch niemand verbunden.', { exact: false })).toBeVisible()
  await board.getByRole('button', { name: 'Zur Web-App' }).click()
  await board.goto('/login')
  await board.getByLabel('Benutzername oder E-Mail').fill(anna.username)
  await board.getByLabel('Passwort').fill(anna.password)
  await board.getByRole('button', { name: 'Anmelden', exact: true }).click()
  await expect(board.getByRole('button', { name: 'Benutzermenü' })).toBeVisible()
  await board.goto('/play?gegner=board')
  await board.getByRole('button', { name: 'Board öffnen und mitspielen' }).click()
  await expect(board).toHaveURL(/\/board$/)
  await expect(board.getByRole('button', { name: `${anna.username} entfernen` })).toBeVisible()
  expect(await board.evaluate(() => localStorage.getItem('darts-iq.refreshToken'))).toBeNull() // Konto bleibt nicht am Board
  await signInAtBoard(board, ben)

  // 3. 301 Straight Out, First to 3: Anna 180 + 121, Ben wirft daneben
  await board.getByRole('radiogroup', { name: 'Startpunkte' }).getByRole('radio', { name: '301', exact: true }).click()
  await board.getByRole('radiogroup', { name: 'Check-out' }).getByRole('radio', { name: 'Straight Out', exact: true }).click()
  await board.getByRole('button', { name: 'X01 starten' }).click()
  await expect(board).toHaveURL(/\/game\/\d+$/)
  await darts(board, 'T20', 'T20', 'T20')
  await expect(board.getByText(new RegExp(`Letzte Aufnahme: ${anna.username} 180`))).toBeVisible()
  await darts(board, 'Miss', 'Miss', 'Miss')
  await darts(board, 'T20', 'T20', 'S1')

  // 4. Beide haben das Leg in ihrer eigenen Statistik
  for (const [user, won] of [[anna, 1], [ben, 0]] as const) {
    const login = await request.post('/api/Auth/Login', { data: { usernameOrEmail: user.username, password: user.password } })
    const headers = { Authorization: `Bearer ${(await login.json()).accessToken}` }
    await expect.poll(async () => {
      const { match } = await (await request.get('/api/Statistics/X01Overview/me', { headers })).json()
      return [match.legsPlayed, match.legsWon]
    }).toEqual([1, won])
  }
})

test('Gelöschtes Board im Browser: „Am Board“ führt zum neuen Einrichten', async ({ page, request }) => {
  const owner = await createActivatedUser(request, 'gone')
  await signIn(page, owner)
  await page.addInitScript(() => {
    if (sessionStorage.getItem('e2e-board-seeded')) return
    sessionStorage.setItem('e2e-board-seeded', '1')
    localStorage.setItem('darts-iq.device', JSON.stringify({ deviceId: 1, name: 'Altes Board', deviceToken: 'gibt-es-nicht' }))
    localStorage.setItem('darts-iq.device-left', '1')
  })
  await page.goto('/play?gegner=board')
  await expect(page.getByText('Das Board „Altes Board“ aus diesem Browser ist gelöscht oder gesperrt.', { exact: false })).toBeVisible()
  await page.getByRole('link', { name: 'Board einrichten und mitspielen' }).click()
  await page.getByRole('button', { name: 'Als Eingabegerät einrichten' }).click()
  await expect(page).toHaveURL(/\/board$/)
  await expect(page.getByRole('button', { name: `${owner.username} entfernen` })).toBeVisible()
})

test('Board einrichten, Spieler per Code verbinden, am Board spielen, abmelden und Gerät sperren', async ({ page: board, request, browser }) => {
  const owner = await createActivatedUser(request, 'bown')
  const player = await createActivatedUser(request, 'bply')
  const boardName = `Board ${owner.username}`.slice(0, 50)

  // 1. Besitzer richtet dieses Gerät als Board ein (danach ist er hier abgemeldet).
  await signIn(board, owner)
  await board.goto('/board/setup')
  await board.getByLabel('Name des Geräts').fill(boardName)
  await board.getByRole('button', { name: 'Als Eingabegerät einrichten' }).click()
  await expect(board).toHaveURL(/\/board$/)
  await expect(board.getByText(boardName, { exact: true })).toBeVisible()
  await expect(board.getByText('Noch niemand verbunden.', { exact: false })).toBeVisible()

  // Das Board lässt sich verlassen und wieder öffnen, ohne es neu einzurichten.
  await board.getByRole('button', { name: 'Zur Web-App' }).click()
  await expect(board.getByRole('link', { name: 'Registrieren' }).first()).toBeVisible()
  await board.getByRole('link', { name: 'Zum Board' }).click()
  await board.getByRole('button', { name: 'Board öffnen' }).click()
  await expect(board.getByText(boardName, { exact: true })).toBeVisible()

  // 2. Spieler verbindet sich vom Handy mit dem Code aus dem QR-Code.
  const phone = await otherDevice(browser, player)
  await phone.goto(`/pair?code=${encodeURIComponent(await pairingCode(board))}`)
  await expect(phone.getByText(`Verbunden mit „${boardName}“`)).toBeVisible()

  // Das Board sieht ihn live (DeviceChanged) in der Liste.
  await expect(board.getByRole('button', { name: `${player.username} abmelden` })).toBeVisible({ timeout: 15_000 })

  // Ohne gekoppelte Kamera sagt das Formular, wie es zur automatischen Erkennung geht.
  await expect(board.getByText('Für die automatische Erkennung', { exact: false })).toBeVisible()

  // Wer sich verbindet, steht sofort in der Aufstellung. Nur gegen sich selbst kann ein Bot nicht spielen.
  const start = board.getByRole('button', { name: 'X01 starten' })
  const removePlayer = board.getByRole('button', { name: `${player.username} entfernen` })
  await expect(removePlayer).toBeVisible()
  await board.getByRole('button', { name: /^Bot$/ }).click()
  await removePlayer.click()
  await expect(start).toBeDisabled()
  await board.getByRole('button', { name: /^Bot .+ entfernen$/ }).click()

  // 3. Spiel am Board: verbundener Spieler + Gast, 301 Straight Out.
  await board.getByRole('button', { name: player.username, exact: true }).click()
  await board.getByRole('button', { name: /^Gast$/ }).click()
  await board.getByRole('textbox', { name: /Name Gast/ }).fill('Gast')
  await board.getByRole('radiogroup', { name: 'Startpunkte' }).getByRole('radio', { name: '301', exact: true }).click()
  await board.getByRole('radiogroup', { name: 'Check-out' }).getByRole('radio', { name: 'Straight Out', exact: true }).click()
  await start.click()
  await expect(board).toHaveURL(/\/game\/\d+$/)

  // Das Board gibt die Darts beider Teilnehmer ein.
  await darts(board, 'T20', 'T20', 'T20')
  await expect(board.getByText(new RegExp(`Letzte Aufnahme: ${player.username} 180`))).toBeVisible()
  await darts(board, 'Miss', 'Miss', 'Miss')
  // Wieder der Spieler am Zug (Rest 121): statt „Letzte Aufnahme“ zeigt die Zeile jetzt den Checkout-Weg.
  await expect(board.getByText('Checkout', { exact: true })).toBeVisible()

  // 4. Zurück zum Board, Spieler abmelden. Ohne Handy (z. B. als Kamera am Stativ) geht es auch per Anmeldung am Board.
  await board.getByRole('link', { name: /Zurück/ }).click()
  await expect(board).toHaveURL(/\/board$/)
  await board.getByRole('button', { name: `${player.username} abmelden` }).click()
  await expect(board.getByText('Noch niemand verbunden.', { exact: false })).toBeVisible()
  await board.getByRole('button', { name: 'Ohne Handy anmelden' }).click()
  await board.getByLabel('Benutzername oder E-Mail').fill(player.username)
  await board.getByLabel('Passwort').fill('falsches-Passwort')
  await board.getByRole('button', { name: 'Verbinden', exact: true }).click()
  await expect(board.getByRole('alert')).toBeVisible()
  await board.getByLabel('Passwort').fill(player.password)
  await board.getByRole('button', { name: 'Verbinden', exact: true }).click()
  await expect(removePlayer).toBeVisible()
  expect(await board.evaluate(() => localStorage.getItem('darts-iq.refreshToken'))).toBeNull() // Konto bleibt nicht am Board
  await board.getByRole('button', { name: `${player.username} abmelden` }).click()
  await expect(board.getByText('Noch niemand verbunden.', { exact: false })).toBeVisible()

  // Der Spieler sieht in den Einstellungen keine Verbindung mehr.
  await phone.goto('/settings')
  await expect(phone.getByRole('heading', { name: 'Eingabegeräte' })).toBeVisible()
  await expect(phone.getByText(`Verbunden mit ${boardName}`)).toHaveCount(0)
  await phone.context().close()

  // 5. Besitzer sperrt das Gerät in den Einstellungen – das Board meldet beim nächsten Laden „nicht mehr freigegeben“.
  const ownerPhone = await otherDevice(browser, owner)
  await ownerPhone.goto('/settings')
  const row = ownerPhone.getByRole('listitem').filter({ hasText: boardName })
  await row.getByRole('button', { name: 'Sperren', exact: true }).click()
  await expect(row.getByText('gesperrt')).toBeVisible()
  await ownerPhone.context().close()

  await board.reload()
  await expect(board.getByRole('heading', { name: 'Gerät nicht mehr freigegeben' })).toBeVisible()
})
