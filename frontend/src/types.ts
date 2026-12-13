export interface Club {
  id: number;
  name: string;
  logoUrl: string | null;
  country: string | null;
  leagueId?: string | null;
  leagueName?: string | null;
  logoAttribution?: string | null;
  logoSourceUrl?: string | null;
}

export interface League { id: string; name: string; country: string; isTopFive: boolean; seniorClubCount: number; rank: number | null; topClubCount: number }

export interface PlayerSearchResult {
  id: number;
  name: string;
  nationality: string | null;
  photoUrl: string | null;
  clubNames?: string[] | null;
}

export interface GamePlayer {
  name: string;
  clubId: number | null;
  lastClubId: number | null;
  score: number;
  connected: boolean;
  guessCooldownUntilUtc?: string | null;
}

export interface GameRoom {
  code: string;
  status: 'Waiting' | 'Playing' | 'Ended';
  pointsToWin: number;
  clubSelectionSeconds: number;
  answerSeconds: number;
  roundNumber: number | null;
  clubSelectionAttempt: number;
  deadlineUtc: string | null;
  currentTurn: number | null;
  winner: number | null;
  player1: GamePlayer;
  player2: GamePlayer | null;
  gameMode: 'Classic' | 'Random5' | 'GuessPlayer';
  leagueMode: 'Global' | 'TopFive' | 'TopClubs' | 'Custom';
  leagueIds: string[];
  randomClubOptions: Club[] | null;
  leagueName?: string | null;
  revealedClubs?: Club[] | null;
  revealSeconds: number;
  revealedPlayerName?: string | null;
  revealedPlayerPhotoUrl?: string | null;
  revealedPlayerPhotoAttribution?: string | null;
  revealedPlayerPhotoSourceUrl?: string | null;
}

export interface SurvivalState {
  status: 'Waiting' | 'Playing' | 'Ended';
  roundNumber: number;
  score: number;
  clubA: Club;
  clubB: Club;
  startedAtUtc: string | null;
  result?: string | null;
  correctPlayerName?: string | null;
}

export interface SoloGuessState {
  status: 'Waiting' | 'Playing' | 'Ended';
  roundNumber: number;
  totalRounds: number;
  score: number;
  revealedClubs: Club[];
  deadlineUtc: string | null;
  cooldownUntilUtc?: string | null;
  result?: string | null;
  correctPlayerName?: string | null;
  correctPlayerPhotoUrl?: string | null;
  lastRoundPlayerName?: string | null;
  lastRoundPlayerPhotoUrl?: string | null;
  correctPlayerPhotoAttribution?: string | null;
  correctPlayerPhotoSourceUrl?: string | null;
  lastRoundPlayerPhotoAttribution?: string | null;
  lastRoundPlayerPhotoSourceUrl?: string | null;
}

export interface TurnChanged {
  currentTurn: number;
  playerName: string;
  reason: string;
}

export interface AcceptedAnswer {
  playerSlot: number;
  playerId: number;
  playerName: string;
  submittedBy: string;
  score: number;
  pointsGained?: number;
}

export interface GameEnded {
  winner: number | null;
  winnerName: string;
  reason: string;
  room: GameRoom;
}

export interface GameInvite {
  roomCode: string;
  fromUserId: string;
  fromDisplayName: string;
}
