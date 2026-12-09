import { api } from './client'
import { tokenStore } from './tokenStore'

export const accountApi = {
  activate: (token: string) =>
    api<{ message: string }>('GET', `/api/Account/Activate?token=${encodeURIComponent(token)}`),

  resendActivation: (email: string) => api<void>('POST', '/api/Account/ResendActivation', { email }),

  forgotPassword: (email: string) => api<void>('POST', '/api/Account/ForgotPassword', { email }),

  resetPassword: (token: string, newPassword: string) =>
    api<void>('POST', '/api/Account/ResetPassword', { token, newPassword }),

  /** Die API meldet danach alle Sitzungen ab – deshalb auch lokal abmelden. */
  async changePassword(currentPassword: string, newPassword: string) {
    await api<void>('POST', '/api/Account/ChangePassword', { currentPassword, newPassword })
    tokenStore.clear()
  },
}
