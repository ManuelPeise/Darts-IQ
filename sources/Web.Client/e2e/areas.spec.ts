import { expect, test } from '@playwright/test'
import { createActivatedUser, signIn } from './support/users'

test('Zwei Bereiche: Spielen und Training', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'area')
  await signIn(page, user)
  await page.goto('/')

  await expect(page.getByRole('heading', { name: 'Was spielst du heute?' })).toBeVisible()
  const nav = page.getByRole('navigation', { name: 'Hauptnavigation' })
  await expect(nav.getByRole('link', { name: 'Lokal' })).toHaveCount(0)
  await expect(nav.getByRole('link', { name: 'Online' })).toHaveCount(0)

  // Spielen: X01, Cricket, Around the Clock – am Gerät nur Gäste/Bots, Mitspieler mit Konto per Einladung
  await nav.getByRole('link', { name: 'Spielen' }).click()
  await expect(page).toHaveURL(/\/play$/)
  await expect(page.getByLabel('Mitspieler einladen')).toBeVisible()
  await page.getByRole('radiogroup', { name: 'Gegner' }).getByRole('radio', { name: 'Gäste & Bots' }).click()
  const playModes = page.getByRole('radiogroup', { name: 'Spielmodus' }).getByRole('radio')
  await expect(playModes).toHaveCount(3)
  await expect(page.getByRole('button', { name: /Mitglied/ })).toHaveCount(0)
  await expect(page.getByRole('button', { name: /Gast/ })).toBeVisible()

  // Training: X01 allein und die Trainingsmodi, ohne Gegner und ohne Cricket
  await nav.getByRole('link', { name: 'Training' }).click()
  await expect(page).toHaveURL(/\/training$/)
  const trainingModes = page.getByRole('radiogroup', { name: 'Spielmodus' }).getByRole('radio')
  await expect(trainingModes).toHaveCount(4)
  await expect(page.getByRole('radio', { name: /^Cricket/ })).toHaveCount(0)
  await expect(page.getByRole('button', { name: /entfernen$/ })).toHaveCount(0)

  // Alte Adressen leiten weiter
  await page.goto('/local')
  await expect(page).toHaveURL(/\/play$/)
})

test('Trainingsspiel erscheint nur unter Training und führt dorthin zurück', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'tra')
  await signIn(page, user)
  await page.goto('/training')
  await page.getByRole('button', { name: 'X01 starten' }).click()

  // Erst auf die Spielseite warten – sonst trifft der Text noch die Trainings-Seite (App-Bar, Überschrift).
  await expect(page).toHaveURL(/\/game\/\d+$/)
  await expect(page.getByRole('main').getByText('Training', { exact: true })).toBeVisible()
  await page.getByRole('link', { name: 'Zurück zu Training' }).click()
  await expect(page).toHaveURL(/\/training$/)
  await expect(page.getByRole('link', { name: new RegExp(user.username) })).toContainText('läuft')

  await page.goto('/play')
  await expect(page.getByText('Noch keine Spiele.')).toBeVisible()
})
