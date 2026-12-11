import { expect, test } from '@playwright/test'
import { linkFromMail } from './support/mailpit'
import { createActivatedUser, newUser } from './support/users'

test('Registrieren, per Mail aktivieren und anmelden', async ({ page, request }) => {
  const user = newUser('reg')

  await page.goto('/register')
  await page.getByLabel('Benutzername').fill(user.username)
  await page.getByLabel('E-Mail').fill(user.email)
  await page.getByLabel('Passwort').fill(user.password)
  await page.getByRole('button', { name: 'Registrieren' }).click()
  await expect(page.getByRole('heading', { name: 'Fast geschafft' })).toBeVisible()

  await page.goto(await linkFromMail(request, user.email, 'activate'))
  await expect(page.getByRole('heading', { name: 'Konto aktiviert' })).toBeVisible()

  await page.getByRole('link', { name: 'Zur Anmeldung' }).click()
  await page.getByLabel('Benutzername oder E-Mail').fill(user.username)
  await page.getByLabel('Passwort', { exact: true }).fill(user.password)
  await page.getByRole('button', { name: 'Anmelden' }).click()

  await expect(page.getByRole('heading', { name: /^Hallo,/ })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Benutzermenü' })).toBeVisible()
})

test('Falsches Passwort zeigt einen Hinweis', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'wrong')
  await page.goto('/login')
  await page.getByLabel('Benutzername oder E-Mail').fill(user.username)
  await page.getByLabel('Passwort', { exact: true }).fill('falsch-falsch')
  await page.getByRole('button', { name: 'Anmelden' }).click()
  await expect(page.getByRole('alert')).toContainText('falsch')
})

test('Passwort vergessen und über den Mail-Link zurücksetzen', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'reset')
  const newPassword = `${user.password}-neu`

  await page.goto('/login')
  await page.getByRole('link', { name: 'Vergessen?' }).click()
  await page.getByLabel('E-Mail').fill(user.email)
  await page.getByRole('button', { name: 'Link senden' }).click()
  await expect(page.getByRole('heading', { name: 'Schau in dein Postfach' })).toBeVisible()

  await page.goto(await linkFromMail(request, user.email, 'reset-password'))
  await page.getByLabel('Neues Passwort').fill(newPassword)
  await page.getByLabel('Passwort wiederholen').fill(newPassword)
  await page.getByRole('button', { name: 'Passwort speichern' }).click()
  await expect(page.getByRole('heading', { name: 'Passwort geändert' })).toBeVisible()

  await page.getByRole('link', { name: 'Zur Anmeldung' }).click()
  await page.getByLabel('Benutzername oder E-Mail').fill(user.email)
  await page.getByLabel('Passwort', { exact: true }).fill(newPassword)
  await page.getByRole('button', { name: 'Anmelden' }).click()
  await expect(page.getByRole('heading', { name: /^Hallo,/ })).toBeVisible()
})

test('Geschützte Seiten leiten ohne Anmeldung zum Login', async ({ page }) => {
  await page.goto('/statistics')
  await expect(page).toHaveURL(/\/login$/)
})

test('Landingpage für Besucher, App für Angemeldete', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByRole('heading', { name: /Jeder Wurf/ })).toBeVisible()
  await page.getByRole('link', { name: 'Kostenlos registrieren' }).click()
  await expect(page).toHaveURL(/\/register$/)
})
