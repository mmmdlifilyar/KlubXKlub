import { authRequest } from './auth';

export interface HistoryStats { totalGames: number; wins: number; losses: number; draws: number; winRate: number; currentStreak: number; bestStreak: number }
export interface HeadToHead { friendUserId: string; friendName: string; wins: number; losses: number; games: number; lastFiveResults: number[] }
export interface MatchSummary { id: number; createdAt: string; mode: string; opponentName: string; myScore: number; opponentScore: number; result: number; leagueFilterJson: string }
export interface HistoryPage { stats: HistoryStats; headToHead: HeadToHead[]; items: MatchSummary[]; totalCount: number; page: number; pageSize: number }
export interface MatchDetail { id: number; createdAt: string; player1Name: string; player2Name: string; mode: string; leagueFilterJson: string; player1Score: number; player2Score: number; winnerSlot: number | null; rounds: Array<{ roundNumber: number; club1Name: string | null; club2Name: string | null; correctPlayerName: string | null; answeredBy: string | null; answeredAtUtc: string | null; timeTakenSeconds: number }> }

export function getHistory(page = 1, filters: { friendUserId?: string; mode?: string; leagueId?: string } = {}) {
  const params = new URLSearchParams({ page: String(page), pageSize: '10' });
  Object.entries(filters).forEach(([key,value]) => { if (value) params.set(key,value); });
  return authRequest<HistoryPage>(`/history?${params}`);
}
export const getMatchDetail = (id: number) => authRequest<MatchDetail>(`/history/${id}`);
