import { api } from './client'
import type { CreateOnlineMatchRequest, OnlineMatchDto, OnlineOverviewDto } from './types'

/** Spiele mit Mitspielern, die ihre Darts selbst eingeben: ausschreiben, Einladungen, Lobby. */
export const onlineApi = {
  create: (request: CreateOnlineMatchRequest) => api<OnlineMatchDto>('POST', '/api/Online/Create', request),
  overview: () => api<OnlineOverviewDto>('GET', '/api/Online/Overview'),
  lobby: () => api<OnlineMatchDto[]>('GET', '/api/Online/Lobby'),
  match: (matchId: number) => api<OnlineMatchDto>('GET', `/api/Online/Match/${matchId}`),
  join: (matchId: number) => api<OnlineMatchDto>('POST', `/api/Online/Join/${matchId}`),
  cancel: (matchId: number) => api<void>('POST', `/api/Online/Cancel/${matchId}`),
  accept: (invitationId: number) => api<OnlineMatchDto>('POST', `/api/Online/AcceptInvitation/${invitationId}`),
  decline: (invitationId: number) => api<void>('POST', `/api/Online/DeclineInvitation/${invitationId}`),
}

/** Query-Keys für den Bereich – werden bei Live-Ereignissen invalidiert. */
export const onlineKeys = {
  all: ['online'] as const,
  overview: ['online', 'overview'] as const,
  lobby: ['online', 'lobby'] as const,
}
