import { expect, type APIRequestContext, type Page } from '@playwright/test'
import { linkFromMail } from './mailpit'

export interface TestUser {
  username: string
  email: string
  password: string
}

/** Eindeutige Testdaten je Aufruf – Tests laufen parallel und unabhängig. */
export function newUser(prefix = 'e2e'): TestUser {
  const id = `${Date.now().toString(36)}${Math.random().toString(36).slice(2, 7)}`
  const username = `${prefix}_${id}`.slice(0, 50)
  return { username, email: `${username}@e2e.darts-iq.local`, password: `Pw!${id}xyz` }
}

/** Registriert und aktiviert einen Benutzer über die API (ohne UI). */
export async function createActivatedUser(request: APIRequestContext, prefix?: string): Promise<TestUser> {
  const user = newUser(prefix)
  const register = await request.post('/api/Account/Register', { data: user })
  expect(register.status(), await register.text()).toBe(201)

  const activatePath = await linkFromMail(request, user.email, 'activate')
  const token = new URL(activatePath, 'http://x').searchParams.get('token')!
  const activate = await request.get('/api/Account/Activate', { params: { token } })
  expect(activate.ok(), await activate.text()).toBeTruthy()
  return user
}

/**
 * Meldet über die API an und legt das Refresh-Token in den Speicher der Seite –
 * die App stellt die Sitzung beim Laden selbst wieder her (wie nach einem Reload).
 */
export async function signIn(page: Page, user: TestUser) {
  const res = await page.request.post('/api/Auth/Login', { data: { usernameOrEmail: user.username, password: user.password } })
  expect(res.ok(), await res.text()).toBeTruthy()
  const { refreshToken } = (await res.json()) as { refreshToken: string }
  await page.addInitScript((token) => {
    if (!sessionStorage.getItem('e2e-seeded')) {
      localStorage.setItem('darts-iq.refreshToken', token)
      sessionStorage.setItem('e2e-seeded', '1')
    }
  }, refreshToken)
}
