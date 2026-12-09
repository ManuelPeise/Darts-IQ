import { expect, test } from '@playwright/test'
import { createActivatedUser, signIn } from './support/users'

test('Bereiche Lokal, Online und Training sind klar getrennt', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'area')
  await signIn(page, user)
  await page.goto('/')

  await expect(page.getByRole('heading', { name: 'Was spielst du heute?' })).toBeVisible()
  const nav = page.getByRole('navigation', { name: 'Hauptnavigation' })

  // Lokal: nur Wettkampfmodi
  await nav.getByRole('link', { name: 'Lokal' }).click()
  await expect(page).toHaveURL(/\/local$/)
  const localModes = page.getByRole('radiogroup', { name: 'Spielmodus' }).getByRole('radio')
  await expect(localModes).toHaveCount(2)
  await expect(localModes.first()).toContainText('X01')

  // Training: nur Trainingsmodi, ohne Gegner
  await nav.getByRole('link', { name: 'Training' }).click()
  await expect(page).toHaveURL(/\/training$/)
  const trainingModes = page.getByRole('radiogroup', { name: 'Spielmodus' }).getByRole('radio')
  await expect(trainingModes).toHaveCount(3)
  await expect(page.getByRole('radio', { name: /^X01/ })).toHaveCount(0)

  // Online: eigener Bereich
  await nav.getByRole('link', { name: 'Online' }).click()
  await expect(page.getByRole('heading', { name: 'Online spielen' })).toBeVisible()
})

test('Trainingsspiel erscheint nur unter Training und führt dorthin zurück', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'tra')
  await signIn(page, user)
  await page.goto('/training')
  await page.getByRole('button', { name: 'Around the Clock starten' }).click()

  // Erst auf die Spielseite warten – sonst trifft der Text noch die Trainings-Seite (App-Bar, Überschrift).
  await expect(page).toHaveURL(/\/game\/\d+$/)
  await expect(page.getByRole('main').getByText('Training', { exact: true })).toBeVisible()
  await page.getByRole('link', { name: 'Zurück zu Training' }).click()
  await expect(page).toHaveURL(/\/training$/)
  await expect(page.getByRole('link', { name: new RegExp(user.username) })).toContainText('läuft')

  await page.goto('/local')
  await expect(page.getByText('Noch keine Spiele.')).toBeVisible()
})
