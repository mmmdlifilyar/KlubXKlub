import type { AuthUser } from './auth';
import { authRequest } from './auth';

export interface FriendUser { id: string; displayName: string }
export interface FriendRequest { id: string; userId: string; displayName: string; createdAt: string }
export interface FriendOverview {
  incoming: FriendRequest[];
  outgoing: FriendRequest[];
  friends: FriendUser[];
}

export const searchUsers = (query: string) =>
  authRequest<FriendUser[]>(`/friends/users?q=${encodeURIComponent(query.trim())}`);
export const getFriendOverview = () => authRequest<FriendOverview>('/friends');
export const sendFriendRequest = (userId: string) =>
  authRequest<void>('/friends/requests', 'POST', { userId });
export const acceptFriendRequest = (id: string) =>
  authRequest<void>(`/friends/requests/${id}/accept`, 'POST');
export const rejectFriendRequest = (id: string) =>
  authRequest<void>(`/friends/requests/${id}/reject`, 'POST');
export const cancelFriendRequest = (id: string) =>
  authRequest<void>(`/friends/requests/${id}`, 'DELETE');
export const removeFriend = (id: string) => authRequest<void>(`/friends/${encodeURIComponent(id)}`, 'DELETE');

export type FriendPageUser = AuthUser;
