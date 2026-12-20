import { expect, test } from '@playwright/test'
import { createActivatedUser, signIn } from './support/users'

test('Profil ändern, öffentlich schalten und ohne Anmeldung ansehen', async ({ page, request, browser }) => {
  const user = await createActivatedUser(request, 'prof')
  const displayName = `Max ${user.username.slice(-5)}`
  await signIn(page, user)

  await page.goto('/profile')
  await page.getByLabel('Anzeigename').fill(displayName)
  await page.getByRole('combobox', { name: 'Land' }).selectOption('DE')
  await page.getByRole('button', { name: 'Speichern', exact: true }).click()
  await expect(page.getByText('Gespeichert.', { exact: true })).toBeVisible()

  // Sichtbarkeit und Freigaben liegen in den Einstellungen.
  await page.getByRole('link', { name: 'Einstellungen' }).click()
  await expect(page).toHaveURL(/\/settings$/)
  await page.getByRole('radio', { name: 'Öffentlich' }).click()
  await expect(page.getByText(/auch ohne Anmeldung/)).toBeVisible()
  await page.getByRole('switch', { name: 'Land' }).click()
  await expect(page.getByRole('switch', { name: 'Land' })).toHaveAttribute('aria-checked', 'true')

  const publicPath = await page.getByRole('link', { name: 'Öffentliche Ansicht' }).getAttribute('href')

  const anonymous = await browser.newContext()
  const visitor = await anonymous.newPage()
  await visitor.goto(publicPath!)
  await expect(visitor.getByRole('heading', { name: displayName })).toBeVisible()
  await expect(visitor.getByText('Deutschland')).toBeVisible()
  await expect(visitor.getByRole('link', { name: 'Anmelden' })).toBeVisible()
  await anonymous.close()
})

test('Privates Profil ist für andere nicht sichtbar', async ({ page, request, browser }) => {
  const owner = await createActivatedUser(request, 'priv')
  const other = await createActivatedUser(request, 'other')
  await signIn(page, owner)
  await page.goto('/settings')
  await page.getByRole('radio', { name: 'Privat' }).click()
  await expect(page.getByText('Nur du siehst dein Profil.')).toBeVisible()
  const path = await page.getByRole('link', { name: 'Öffentliche Ansicht' }).getAttribute('href')

  const ctx = await browser.newContext()
  const otherPage = await ctx.newPage()
  await signIn(otherPage, other)
  await otherPage.goto(path!)
  await expect(otherPage.getByText('Dieses Profil gibt es nicht oder es ist nicht sichtbar.')).toBeVisible()
  await ctx.close()
})

test('App-Bar: Navigation und Abmelden', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'nav')
  await signIn(page, user)
  await page.goto('/')

  await page.getByRole('navigation', { name: 'Hauptnavigation' }).getByRole('link', { name: 'Statistiken' }).click()
  await expect(page.getByRole('heading', { name: 'Statistiken', exact: true })).toBeVisible()
  await expect(page.getByRole('radio', { name: /^Gesamt 3-Dart-Ø/ })).toBeVisible()

  await page.getByRole('button', { name: 'Benutzermenü' }).click()
  await page.getByRole('menuitem', { name: 'Profil' }).click()
  await expect(page.getByRole('heading', { name: 'Profil', exact: true })).toBeVisible()

  await page.getByRole('button', { name: 'Benutzermenü' }).click()
  await page.getByRole('menuitem', { name: 'Abmelden' }).click()
  await expect(page).toHaveURL(/\/login$/)
})
