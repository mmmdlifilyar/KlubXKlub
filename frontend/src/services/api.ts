import type { Club, League, PlayerSearchResult } from '../types';

export const apiBaseUrl = (import.meta.env.VITE_API_BASE_URL ?? 'https://localhost:58268')
  .replace(/\/$/, '');

async function getJson<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(`${apiBaseUrl}${path}`, { signal });
  if (!response.ok) {
    const body = await response.text();
    throw new Error(body || `Sorğu alınmadı (${response.status}).`);
  }
  return response.json() as Promise<T>;
}

export const getClubs = (query: string, leagueIds: string[] = [], signal?: AbortSignal, topClubsOnly = false) => {
  const leagueQuery = leagueIds.map(id => `&leagueId=${encodeURIComponent(id)}`).join('');
  const topQuery = topClubsOnly ? '&topClubsOnly=true' : '';
  const path = query.trim().length >= 2
    ? `/clubs?q=${encodeURIComponent(query.trim())}${leagueQuery}${topQuery}`
    : `/clubs?page=1&pageSize=20${leagueQuery}${topQuery}`;
  return getJson<Club[]>(path, signal);
};

export const getClub = (id: number) => getJson<Club>(`/clubs/${id}`);

export const searchPlayers = (query: string, signal?: AbortSignal) =>
  getJson<PlayerSearchResult[]>(`/players/search?q=${encodeURIComponent(query.trim())}`, signal);

export const getLeagues = (query = '') => getJson<League[]>(`/leagues?q=${encodeURIComponent(query)}`);

export interface GameModeOption { id: string; title: string; description: string; supportsSolo: boolean; supportsMultiplayer: boolean; settings: string[] }
export interface GameGroupOption { id: string; title: string; description: string; modes: GameModeOption[] }
export const getGameRegistry = () => getJson<GameGroupOption[]>('/games/registry');
