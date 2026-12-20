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
