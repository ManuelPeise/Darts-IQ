import { expect, test } from '@playwright/test'
import { chooseMode, darts, dart, replaceBotWithGuest } from './support/game'
import { createActivatedUser, signIn } from './support/users'

test('Segment-Training: 15 Darts auf die 20 bis zum Ergebnis', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'seg')
  await signIn(page, user)
  await page.goto('/')

  await chooseMode(page, 'Segment-Training')
  await page.getByLabel('Zielfeld').selectOption('20')
  await page.getByLabel('Ring').selectOption({ label: 'Single' })
  await page.getByRole('radiogroup', { name: 'Anzahl Darts' }).getByRole('radio', { name: '15' }).click()
  // Den Bot entfernen → Solo-Training
  await page.getByRole('button', { name: /^Bot · Stufe \d entfernen$/ }).click()
  await page.getByRole('button', { name: 'Segment-Training starten' }).click()

  // Training startet mit der Dartscheibe – für den Test zur Tastatur wechseln.
  await page.getByRole('button', { name: 'Zur Tastatur wechseln' }).click()
  for (let i = 0; i < 15; i++) await dart(page, '20')

  await expect(page.getByText('Geschafft!')).toBeVisible()
  await expect(page.getByRole('listitem').filter({ hasText: user.username })).toContainText('15 Treffer')
})

test('Cricket: drei Treffer schließen die 20', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'cri')
  await signIn(page, user)
  await page.goto('/')

  await chooseMode(page, 'Cricket')
  await replaceBotWithGuest(page, 'Gast')
  await page.getByRole('button', { name: 'Cricket starten' }).click()

  await dart(page, 'T20')
  const row20 = page.getByRole('row', { name: /^20/ })
  await expect(row20.getByRole('img', { name: 'geschlossen' })).toHaveCount(1)
  await darts(page, 'T20', 'Miss')
  // 2. Triple auf die geschlossene 20 = 60 Punkte
  await expect(page.getByRole('columnheader', { name: new RegExp(user.username) })).toContainText('60')
})

test('Dartscheibe: Eingabe per Antippen', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'board')
  await signIn(page, user)
  await page.goto('/')
  await chooseMode(page, 'Around the Clock')
  await page.getByRole('button', { name: /^Bot · Stufe \d entfernen$/ }).click()
  await page.getByRole('button', { name: 'Around the Clock starten' }).click()

  await page.getByRole('button', { name: '1', exact: true }).first().click()
  await expect(page.getByLabel('Aktuelle Aufnahme')).toContainText('1')
  await expect(page.locator('[aria-live="polite"]').first()).toContainText(/Ziel\s*2/)
})
