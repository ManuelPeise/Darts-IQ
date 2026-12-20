import { expect, test } from '@playwright/test'
import { createActivatedUser, signIn } from './support/users'

test('Statistik zeigt Gesamt, Training und Match und wechselt die Details', async ({ page, request }) => {
  const user = await createActivatedUser(request, 'stat')
  await signIn(page, user)
  await page.goto('/statistics')

  const areas = page.getByRole('radiogroup', { name: 'Bereich' })
  await expect(areas.getByRole('radio')).toHaveCount(3)
  await expect(page.getByRole('heading', { name: 'Gesamt im Detail' })).toBeVisible()
  await expect(page.getByText('Matches', { exact: true })).toBeVisible()

  await areas.getByRole('radio', { name: /^Training/ }).click()
  await expect(page.getByRole('heading', { name: 'Training im Detail' })).toBeVisible()
  await expect(page.getByText('Matches', { exact: true })).toHaveCount(0)
  await expect(page.getByText('Noch keine Versuche auf ein Doppel.')).toBeVisible()
  // Alle Abfragen sind angekommen, auch ohne Spiele
  await expect(page.getByText('Lädt …')).toHaveCount(0)
  await expect(page.getByText('Konnte nicht geladen werden.')).toHaveCount(0)
})
