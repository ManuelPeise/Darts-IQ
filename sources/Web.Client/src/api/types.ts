// Spiegel der DTOs aus Shared.Models/External. Enums kommen als Strings, null-Werte werden weggelassen.
// TODO: später aus /openapi/v1.json generieren (openapi-typescript), sobald das Schema stabil ist.

export interface UserDto {
  id: number
  username: string
  email: string
  roles: string[]
}

export interface AuthResponse {
  accessToken: string
  accessTokenExpiresAt: string
  refreshToken: string
  refreshTokenExpiresAt: string
  user: UserDto
}

export interface LoginRequest {
  usernameOrEmail: string
  password: string
}

export interface RegisterRequest {
  username: string
  email: string
  password: string
}

export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  errors?: Record<string, string[]>
}

export type GameMode = 'X01' | 'Cricket' | 'AroundTheClock' | 'Bobs27' | 'SegmentTraining'
export type GameStatus = 'InProgress' | 'Finished'
/** Bereich: Spielen (Wettkampf, auch mit eingeladenen Mitspielern) oder Training */
export type GameKind = 'Match' | 'Training'
export type ParticipantType = 'User' | 'Guest' | 'Bot'
export type X01OutMode = 'Double' | 'Straight'
export type ThrowStatus = 'Accepted' | 'Duplicate' | 'Rejected' | 'Conflict'
export type ThrowRejectReason =
  | 'InvalidDart'
  | 'UnknownParticipant'
  | 'NotYourTurn'
  | 'GameFinished'
  | 'NothingToUndo'
  | 'TurnLocked'
  | 'NothingToRedo'

export interface X01Settings {
  startScore: number
  outMode: X01OutMode
  legsToWin: number
}

export interface CricketSettings {
  legsToWin: number
}

export interface SegmentTrainingSettings {
  /** 1–20 oder 25 (Bull) */
  targetSegment: number
  /** 1 = Single, 2 = Double, 3 = Triple (Bull: 1 = Outer, 2 = Bullseye) */
  targetMultiplier: number
  /** Vielfaches von 3, max. 300 */
  dartCount: number
}

export interface CreateParticipantRequest {
  type: ParticipantType
  username?: string
  guestName?: string
  botLevel?: number
  /** Bot aus dem Katalog (ersetzt botLevel) */
  botKey?: string
  /** Eigener Bot */
  botId?: number
}

/** Automatic: Kamera zählt und die App sagt an. Manual: Eingabe in der Web-App, der Browser sagt an. */
export type GameInputMode = 'Manual' | 'Automatic'

/** Kamera-Spiel: welche Darts nach dem Ziehen geprüft werden. Off = Ziehen bestätigt. */
export type DetectionReview = 'Off' | 'Estimated' | 'All'

export interface CreateGameRequest {
  /** Automatic nur am Board mit gekoppelter Kamera; ohne Angabe Manual. */
  inputMode?: GameInputMode
  /** Nur bei Automatic; ohne Angabe All. */
  detectionReview?: DetectionReview
  mode: GameMode
  /** Bereich, in dem das Spiel gestartet wird */
  kind?: GameKind
  x01?: X01Settings
  cricket?: CricketSettings
  segmentTraining?: SegmentTrainingSettings
  participants: CreateParticipantRequest[]
  startingParticipantIndex: number
}

export interface DartDto {
  segment: number
  multiplier: number
  label: string
  score: number
}

export interface TurnDto {
  participantId: number
  turnNumber: number
  darts: DartDto[]
  points: number
  isBust: boolean
  isComplete: boolean
}

export interface LegDto {
  legNumber: number
  starterParticipantId: number
  winnerParticipantId?: number
  turns: TurnDto[]
}

export interface ParticipantStateDto {
  id: number
  name: string
  type: ParticipantType
  userId?: number
  botLevel?: number
  botKey?: string | null
  legsWon: number
  remaining?: number
  score?: number
  target?: string
  progress?: number
  cricketMarks?: Record<string, number>
  dartsRemaining?: number
  hitRate?: number
  isFinished: boolean
}

export type GameEndReason = 'Regular' | 'Forfeit' | 'Timeout'

export type AnnouncementKind = 'GameStart' | 'ThrowFirst' | 'PlayerCall' | 'Score' | 'Bust' | 'LegWon' | 'MatchWon'

export interface AnnouncementDto {
  sequence: number
  kind: AnnouncementKind
  /** Englisch, fertig zum Sprechen. */
  text: string
}

export interface AnnouncementsDto {
  cursor: number
  items: AnnouncementDto[]
}

export interface GameStateDto {
  gameId: number
  inputMode: GameInputMode
  detectionReview: DetectionReview
  /** Nummer der letzten Ansage; bei Änderung neue abholen. */
  announcementCount: number
  mode: GameMode
  kind: GameKind
  /** Gibt die Darts von Gästen und Bots ein (Konto) … */
  createdByUserId: number | null
  /** … oder das Eingabegerät, an dem das Spiel angelegt wurde */
  createdByDeviceId: number | null
  endReason: GameEndReason
  status: GameStatus
  version: number
  x01?: X01Settings
  cricket?: CricketSettings
  segmentTraining?: SegmentTrainingSettings
  participants: ParticipantStateDto[]
  currentLegNumber: number
  currentParticipantId?: number
  dartsInCurrentTurn: number
  suggestions: string[]
  winnerParticipantId?: number
  canUndo: boolean
  canRedo: boolean
  isBotTurn: boolean
  legs: LegDto[]
  startedAt: string
  finishedAt?: string
}

export interface ThrowResponseDto {
  status: ThrowStatus
  rejectReason?: ThrowRejectReason
  dart?: DartDto
  state: GameStateDto
}

export interface GameSummaryDto {
  gameId: number
  mode: GameMode
  kind: GameKind
  status: GameStatus
  participants: string[]
  winnerName?: string
  startedAt: string
  finishedAt?: string
}

export interface PagedResult<T> {
  items: T[]
  totalCount: number
  page: number
  pageSize: number
}

export type ProfileVisibility = 'Private' | 'Members' | 'Public'
export type ProfileField = 'RealName' | 'DateOfBirth' | 'Age' | 'Country' | 'Bio' | 'ProfilePicture' | 'Statistics'

export interface UserProfileDto {
  userId: number
  username: string
  displayName?: string
  firstName?: string
  lastName?: string
  /** ISO-Datum yyyy-MM-dd */
  dateOfBirth?: string
  country?: string
  bio?: string
  profilePictureUrl?: string
  profilePictureUpdatedAt?: string
  visibility: ProfileVisibility
  sharedFields: ProfileField[]
  visibilityChangedAt?: string
}

/** Ersetzt alle Felder – nicht gesetzte Werte werden geleert. */
export interface UpdateProfileRequest {
  displayName?: string | null
  firstName?: string | null
  lastName?: string | null
  dateOfBirth?: string | null
  country?: string | null
  bio?: string | null
}

export interface UpdateVisibilityRequest {
  visibility: ProfileVisibility
  sharedFields: ProfileField[]
}

export interface PublicProfileDto {
  userId: number
  displayName: string
  firstName?: string
  lastName?: string
  dateOfBirth?: string
  age?: number
  country?: string
  bio?: string
  profilePictureUrl?: string
}

// ---- Statistiken ----

export type StatisticsPeriod = 'Day' | 'Week' | 'Month'

export interface StatisticsQuery {
  from?: string
  to?: string
  mode?: GameMode
  kind?: GameKind
  excludeBotGames?: boolean
}

export interface X01SummaryDto {
  userId: number
  matchesPlayed: number
  matchesWon: number
  legsPlayed: number
  legsWon: number
  dartsThrown: number
  threeDartAverage: number
  first9Average: number
  /** Letzte 10 Legs; fehlt, solange es nicht mehr gibt. */
  recentAverage?: number
  checkoutAttempts: number
  checkoutHits: number
  checkoutRate: number
  highestFinish?: number
  bestLegDarts?: number
  bestLegAverage?: number
  count180: number
  count140Plus: number
  count100Plus: number
}

export interface X01OverviewDto {
  total: X01SummaryDto
  training: X01SummaryDto
  match: X01SummaryDto
}

export interface CheckoutRateDto {
  attempts: number
  hits: number
  hitRate: number
}

export interface CheckoutDoubleDto extends CheckoutRateDto {
  /** 25 = Bull. */
  segment: number
  label: string
  missedInside: number
  missedOutside: number
  missedOther: number
  /** Median in mm; fehlt ohne genügend Kamera-Darts und bei Bull. */
  deviation?: { darts: number; outwardMm: number; clockwiseMm: number }
  /** Genaue Lagen in mm (Normmaße), y nach oben. */
  points: { x: number; y: number; isHit: boolean }[]
}

/** Nur Double Out. */
export interface CheckoutStatsDto {
  total: CheckoutRateDto
  byDart: CheckoutRateDto[]
  underPressure: CheckoutRateDto
  withoutPressure: CheckoutRateDto
  legsLost: number
  legsLostWithChance: number
  doubles: CheckoutDoubleDto[]
}

/** Aufnahmen aus abgeschlossenen Legs. */
export interface X01DetailsDto {
  visits: number
  busts: number
  bustRate: number
  scores: { from: number; to: number; count: number; percent: number }[]
  /** Punkte je Dart für den ersten, zweiten und dritten Dart. */
  dartAverages: number[]
  /** Nach Restpunkten zu Beginn der Aufnahme, nur Double Out. */
  checkouts: { from: number; to: number; chances: number; hits: number; hitRate: number }[]
  legsStarted: number
  legsStartedWon: number
  legsReceived: number
  legsReceivedWon: number
}

export interface TrendPointDto {
  periodStart: string
  legs: number
  threeDartAverage: number
  first9Average: number
  checkoutRate: number
}

export interface HeatmapCellDto {
  segment: number
  multiplier: number
  label: string
  count: number
  /** Davon ohne genaue Lage (von Hand eingegeben). */
  withoutPosition: number
  percent: number
}

export interface HeatmapDto {
  totalDarts: number
  misses: number
  cells: HeatmapCellDto[]
  /** Genaue Lagen in mm (Normmaße), y nach oben. */
  points: { x: number; y: number }[]
}

export interface TrainingStatsDto {
  bobs27: { games: number; bestScore?: number; averageScore?: number; completed: number }
  aroundTheClock: { games: number; completed: number; bestDarts?: number; averageDarts?: number }
  segmentTraining: { target: string; sessions: number; darts: number; hits: number; hitRate: number; bestSessionHitRate: number }[]
  cricket: { legsPlayed: number; legsWon: number; marksPerRound: number }
}

// ---- Mitspieler mit Konto (Einladungen, Lobby) ----

export type OnlineStarter = 'Host' | 'Opponent' | 'Random'
export type OnlineMatchStatus = 'Open' | 'Started' | 'Cancelled'

export interface OnlinePlayerDto {
  userId: number
  username: string
}

export interface CreateOnlineMatchRequest {
  mode: GameMode
  x01?: X01Settings
  cricket?: CricketSettings
  isPublic: boolean
  inviteUsername?: string
  starter: OnlineStarter
}

export interface OnlineMatchDto {
  matchId: number
  mode: GameMode
  x01?: X01Settings
  cricket?: CricketSettings
  isPublic: boolean
  starter: OnlineStarter
  status: OnlineMatchStatus
  maxPlayers: number
  host: OnlinePlayerDto
  players: OnlinePlayerDto[]
  invitedPlayers: OnlinePlayerDto[]
  gameId?: number
  createdAt: string
}

export interface InvitationDto {
  invitationId: number
  matchId: number
  from: OnlinePlayerDto
  mode: GameMode
  x01?: X01Settings
  cricket?: CricketSettings
  createdAt: string
  expiresAt: string
}

export interface OnlineActiveGameDto {
  gameId: number
  mode: GameMode
  participants: string[]
  isMyTurn: boolean
  startedAt: string
}

export interface OnlineOverviewDto {
  waitingMatches: OnlineMatchDto[]
  invitations: InvitationDto[]
  activeGames: OnlineActiveGameDto[]
}

export interface PresenceDto {
  userId: number
  isOnline: boolean
  offlineSince?: string
}

// ---------------------------------------------------------------- Eingabegeräte (Board-Modus)

export interface RegisterDeviceResponse {
  deviceId: number
  name: string
  /** Nur bei der Registrierung sichtbar – wird auf dem Gerät gespeichert. */
  deviceToken: string
}

export interface DeviceAuthResponse {
  accessToken: string
  accessTokenExpiresAt: string
  deviceId: number
  name: string
}

export interface InputDeviceDto {
  deviceId: number
  name: string
  isBlocked: boolean
  createdAt: string
  lastSeenAt: string | null
  activePlayers: number
}

export interface PairingCodeDto {
  code: string
  expiresAt: string
  /** Fertiger Link aus der API-Konfiguration (Device:PairingUrl); null = aus der aktuellen Adresse bilden. */
  pairUrl: string | null
}

export interface DeviceSessionDto {
  deviceId: number
  deviceName: string
  userId: number
  username: string
  displayName: string | null
  startedAt: string
  lastActivityAt: string
}

// ---------------------------------------------------------------- Kamera am Board

export type SensorState = 'Starting' | 'Calibrating' | 'Ready' | 'Running' | 'Paused' | 'Error' | 'WaitingForEmpty'

export interface SensorStatusDto {
  isPaired: boolean
  sensorId?: number
  name?: string
  /** Meldet sich regelmäßig. */
  isOnline: boolean
  state?: SensorState
  /** Ursache einer Störung. */
  problem?: string
  lastSeenAt?: string
}

/** Held = wartet, WinPending = beendet das Spiel beim Ziehen, Extra = überzählig, Late = erst nach Übernahme. */
export type DetectionOutcome = 'Held' | 'Counted' | 'WinPending' | 'Extra' | 'Late' | 'Removed' | 'Ignored'

export interface VisitDartDto {
  detectionId: number
  segment: number
  multiplier: 1 | 2 | 3
  label: string
  /** Geschätzt und noch nicht geprüft. */
  isEstimated: boolean
  isManual: boolean
  /** Muss laut Prüfstufe noch bestätigt werden. */
  needsReview: boolean
  outcome: DetectionOutcome
  /** Lage in mm (Normmaße), Ursprung Bullseye, y nach oben; fehlt, wenn nicht bekannt. */
  positionXMm?: number | null
  positionYMm?: number | null
}

/** Alle Darts zwischen zwei leeren Scheiben. */
export interface VisitDto {
  visitId: number
  /** AwaitingReview = gezogen, Darts noch prüfen; AwaitingDarts = gezogen, aber es fehlen Darts. */
  status: 'Open' | 'AwaitingReview' | 'AwaitingDarts' | 'Closed'
  /** Fehlt, solange die Aufnahme keinem Spieler zugeordnet ist. */
  gameId?: number
  participantId?: number
  missingDarts: number
  canCorrect: boolean
  darts: VisitDartDto[]
}

export interface CurrentVisitDto {
  activeGameId?: number
  visit?: VisitDto
  /** Darts des Nächsten, die auf den Abschluss dieser Aufnahme warten. */
  waitingDarts: number
}

// ---------------------------------------------------------------- Bots

export type BotArchetype = 'Rookie' | 'Gambler' | 'Choker' | 'ComebackKing' | 'Scorer' | 'Finisher' | 'Professional' | 'Machine' | 'Custom'

export interface BotPersonality {
  consistency: number
  pressureResistance: number
  confidence: number
  aggression: number
  focus: number
  resilience: number
  clutchFactor: number
  adaptability: number
}

export interface StyleAnalysisDto {
  enough: boolean
  message: string | null
  gamesAnalysed: number
  darts: number
  /** Voraussetzung für die Vorlage „Wie ich“ */
  minGames: number
  minDarts: number
  scoringAverage: number | null
  trebleRate: number | null
  doubleRate: number | null
  matchDartRate: number | null
  favoriteDoubles: string[]
  strengthLevel: number
  skill: BotDto['skill']
  personality: BotPersonality
}

export interface BotStatsDto {
  games: number
  wins: number
  legsPlayed: number
  legsWon: number
  average: number | null
  doubleRate: number | null
  count180: number
  count140Plus: number
  highestCheckout: number | null
}

export interface BotHistoryDto {
  gameId: number
  playedAt: string
  won: boolean
  profileVersion: number
  changes: { key: string; label: string; from: number; to: number }[]
}

export interface BotDto {
  /** System-Bot (z. B. "professional") oder eigener Bot ("own-{id}") */
  key: string
  /** Id eigener Bots, sonst null */
  id: number | null
  baseBotKey: string | null
  profileVersion: number
  gamesPlayed: number
  gamesWon: number
  name: string
  archetype: BotArchetype
  description: string
  /** Vergleichbare Stärke 1–5 */
  strengthLevel: number
  skill: { overall: number; scoring: number; doubles: number; bull: number; checkout: number; scoringConsistency: number }
  personality: BotPersonality
}
