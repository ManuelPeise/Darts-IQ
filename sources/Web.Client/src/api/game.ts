import { api, ApiError, apiWithStatus } from './client'
import type {
  AnnouncementsDto,
  CreateGameRequest,
  GameInputMode,
  GameKind,
  GameStateDto,
  GameSummaryDto,
  PagedResult,
  ProblemDetails,
  ThrowResponseDto,
} from './types'

const DOMAIN_STATUSES = [409, 422]

/** 409 kommt auch ohne Spielstand (Spiel beendet, Kamera-Aufnahme offen) – dann als Fehler behandeln. */
async function change(path: string, body: unknown): Promise<ThrowResponseDto> {
  const res = await apiWithStatus<ThrowResponseDto | ProblemDetails>('POST', path, body, DOMAIN_STATUSES)
  if ('state' in res) return res
  throw new ApiError(res.status ?? 409, res)
}

export const gameApi = {
  create: (request: CreateGameRequest) => api<GameStateDto>('POST', '/api/Game/Create', request),

  list: (page = 1, pageSize = 20, kind?: GameKind) =>
    api<PagedResult<GameSummaryDto>>('GET', `/api/Game/List?page=${page}&pageSize=${pageSize}${kind ? `&kind=${kind}` : ''}`),

  state: (gameId: number) => api<GameStateDto>('GET', `/api/Game/State/${gameId}`),

  /** Neue Ansagen für den Browser; im Kamera-Spiel immer leer. */
  announcements: (gameId: number, after: number) => api<AnnouncementsDto>('GET', `/api/Game/Announcements/${gameId}?after=${after}`),

  setInputMode: (gameId: number, inputMode: GameInputMode) => api<GameStateDto>('POST', `/api/Game/InputMode/${gameId}`, { inputMode }),

  throwDart: (
    gameId: number,
    dart: { throwId: string; participantId: number; expectedVersion: number; segment: number; multiplier: number },
  ) => change(`/api/Game/Throw/${gameId}`, dart),

  undo: (gameId: number, expectedVersion: number) => change(`/api/Game/Undo/${gameId}`, { expectedVersion }),

  redo: (gameId: number, expectedVersion: number) => change(`/api/Game/Redo/${gameId}`, { expectedVersion }),

  forfeit: (gameId: number) => api<GameStateDto>('POST', `/api/Game/Forfeit/${gameId}`),

  claimTimeoutWin: (gameId: number) => api<GameStateDto>('POST', `/api/Game/ClaimTimeoutWin/${gameId}`),

  botThrow: (gameId: number, expectedVersion: number) => change(`/api/Game/BotThrow/${gameId}`, { expectedVersion }),
}
