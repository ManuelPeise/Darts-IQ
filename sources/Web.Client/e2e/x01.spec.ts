import { expect, test } from '@playwright/test'
import { chooseMode, darts, dart, openDeviceGame, replaceBotWithGuest } from './support/game'
import { createActivatedUser, signIn } from './support/users'

test('X01 301 Straight Out gegen einen Gast bis zum Sieg, inkl. Rückgängig', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'x01')
  await signIn(page, user)
  await page.goto('/play')
  await openDeviceGame(page)

  await chooseMode(page, 'X01')
  await page.getByRole('radiogroup', { name: 'Startpunkte' }).getByRole('radio', { name: '301', exact: true }).click()
  await page.getByRole('radiogroup', { name: 'Check-out' }).getByRole('radio', { name: 'Straight Out', exact: true }).click()
  await page.getByRole('radiogroup', { name: 'Legs zum Sieg' }).getByRole('radio', { name: '3', exact: true }).click()
  await replaceBotWithGuest(page, 'Gast')
  await page.getByRole('button', { name: 'X01 starten' }).click()

  await expect(page).toHaveURL(/\/game\/\d+$/)
  await expect(page.getByText('Leg 1 · First to 3')).toBeVisible()

  // Rückgängig innerhalb der Aufnahme
  await dart(page, 'T20')
  await expect(page.getByLabel('Aktuelle Aufnahme')).toContainText('T20')
  await page.getByRole('button', { name: 'Rückgängig' }).click()
  await expect(page.getByLabel('Aktuelle Aufnahme')).not.toContainText('T20')

  const guestMisses = () => darts(page, 'Miss', 'Miss', 'Miss')
  const my180 = () => darts(page, 'T20', 'T20', 'T20')
  const myFinish121 = () => darts(page, 'T20', 'T20', '1')

  // Leg 1: ich beginne · Leg 2: Gast beginnt (Anwurf wechselt) · Leg 3: ich beginne
  await my180(); await guestMisses(); await myFinish121()
  await expect(page.getByText('Leg 2 · First to 3')).toBeVisible()
  await guestMisses(); await my180(); await guestMisses(); await myFinish121()
  await expect(page.getByText('Leg 3 · First to 3')).toBeVisible()
  await my180(); await guestMisses(); await myFinish121()

  await expect(page.getByText(`${user.username} gewinnt`)).toBeVisible()
  await expect(page.getByRole('listitem').filter({ hasText: user.username })).toContainText('Legs 3')

  // Spiel taucht in "Letzte Spiele" auf
  await page.getByRole('link', { name: 'Neues Spiel' }).click()
  await expect(page.getByRole('link', { name: new RegExp(`${user.username} vs\\. Gast`) })).toContainText(`Sieger: ${user.username}`)
})

test('Bot-Spiel: der Bot wirft selbstständig', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'bot')
  await signIn(page, user)
  await page.goto('/play')
  await openDeviceGame(page)
  await chooseMode(page, 'X01')
  await page.getByRole('button', { name: 'X01 starten' }).click()

  await darts(page, '20', '20', '20')
  // Nach meiner Aufnahme ist der Bot dran und wirft drei Darts, dann bin ich wieder am Zug.
  await expect(page.getByText(/Letzte Aufnahme: The /)).toBeVisible({ timeout: 15_000 })
  await expect(page.getByRole('button', { name: '20', exact: true })).toBeEnabled()
})
