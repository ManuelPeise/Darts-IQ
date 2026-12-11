import { api, apiWithStatus } from './client'
import type {
  CreateGameRequest,
  GameKind,
  GameStateDto,
  GameSummaryDto,
  PagedResult,
  ThrowResponseDto,
} from './types'

const DOMAIN_STATUSES = [409, 422]

export const gameApi = {
  create: (request: CreateGameRequest) => api<GameStateDto>('POST', '/api/Game/Create', request),

  list: (page = 1, pageSize = 20, kind?: GameKind) =>
    api<PagedResult<GameSummaryDto>>('GET', `/api/Game/List?page=${page}&pageSize=${pageSize}${kind ? `&kind=${kind}` : ''}`),

  state: (gameId: number) => api<GameStateDto>('GET', `/api/Game/State/${gameId}`),

  throwDart: (
    gameId: number,
    dart: { throwId: string; participantId: number; expectedVersion: number; segment: number; multiplier: number },
  ) => apiWithStatus<ThrowResponseDto>('POST', `/api/Game/Throw/${gameId}`, dart, DOMAIN_STATUSES),

  undo: (gameId: number, expectedVersion: number) =>
    apiWithStatus<ThrowResponseDto>('POST', `/api/Game/Undo/${gameId}`, { expectedVersion }, DOMAIN_STATUSES),

  redo: (gameId: number, expectedVersion: number) =>
    apiWithStatus<ThrowResponseDto>('POST', `/api/Game/Redo/${gameId}`, { expectedVersion }, DOMAIN_STATUSES),

  forfeit: (gameId: number) => api<GameStateDto>('POST', `/api/Game/Forfeit/${gameId}`),

  claimTimeoutWin: (gameId: number) => api<GameStateDto>('POST', `/api/Game/ClaimTimeoutWin/${gameId}`),

  botThrow: (gameId: number, expectedVersion: number) =>
    apiWithStatus<ThrowResponseDto>('POST', `/api/Game/BotThrow/${gameId}`, { expectedVersion }, DOMAIN_STATUSES),
}
