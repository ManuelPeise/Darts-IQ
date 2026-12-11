import { expect, type Page } from '@playwright/test'

/** Einen Dart über die Zahlentastatur eingeben, z. B. dart(page, 'T20'), dart(page, 'D16'), dart(page, 'Miss'). */
export async function dart(page: Page, label: string) {
  if (label === 'Miss' || label === 'Bull' || label === '25') {
    await page.getByRole('button', { name: label, exact: true }).click()
  } else {
    const m = /^([SDT]?)(\d+)$/.exec(label)
    if (!m) throw new Error(`Unbekannter Dart: ${label}`)
    const ring = m[1] === 'T' ? 'Triple' : m[1] === 'D' ? 'Double' : 'Single'
    if (ring !== 'Single') await page.getByRole('radio', { name: ring, exact: true }).click()
    await page.getByRole('button', { name: m[2], exact: true }).click()
  }
  // Warten, bis die Antwort der API verarbeitet ist: keine gesperrte Taste mehr.
  // (Nach dem letzten Dart verschwindet die Tastatur, während der Bot wirft ebenfalls – beides zählt als fertig.)
  await expect(page.locator('button[disabled]').filter({ hasText: /^20$/ })).toHaveCount(0)
}

export async function darts(page: Page, ...labels: string[]) {
  for (const l of labels) await dart(page, l)
}

/** Auf /play das Formular für Spiele am eigenen Gerät (Gäste & Bots) öffnen. */
export async function openDeviceGame(page: Page) {
  await page.getByRole('radiogroup', { name: 'Gegner' }).getByRole('radio', { name: 'Gäste & Bots' }).click()
}

/** Neues Spiel auf der Startseite: Modus wählen. */
export async function chooseMode(page: Page, label: string) {
  await page.getByRole('radio', { name: new RegExp(`^${label}`) }).click()
}

/** Ersten Bot entfernen und einen Gast hinzufügen (Gast-Darts gibt der Test selbst ein → deterministisch). */
export async function replaceBotWithGuest(page: Page, guestName = 'Gast') {
  await page.getByRole('button', { name: /^Bot · Stufe \d entfernen$/ }).click()
  await page.getByRole('button', { name: /Gast/ }).first().click()
  await page.getByRole('textbox', { name: /Name Gast/ }).fill(guestName)
}
