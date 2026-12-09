import { api } from './client'
import { tokenStore } from './tokenStore'
import type { AuthResponse, LoginRequest, RegisterRequest } from './types'

export async function login(request: LoginRequest) {
  const auth = await api<AuthResponse>('POST', '/api/Auth/Login', request)
  tokenStore.set(auth)
  return auth.user
}

export async function logout() {
  const refreshToken = tokenStore.refreshToken
  tokenStore.clear()
  if (refreshToken) {
    await api<void>('POST', '/api/Auth/Logout', { refreshToken }).catch(() => undefined)
  }
}

export function register(request: RegisterRequest) {
  return api<unknown>('POST', '/api/Account/Register', request)
}
