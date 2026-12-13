import { apiBaseUrl } from './api';

export interface AuthUser {
  id: string;
  displayName: string;
  email: string;
}

interface CsrfResponse { requestToken: string }
interface ProviderResponse { googleEnabled: boolean }

let csrfToken: string | null = null;

async function readError(response: Response) {
  const body = await response.text();
  try {
    const parsed = JSON.parse(body) as { message?: string; detail?: string; title?: string };
    return parsed.message ?? parsed.detail ?? parsed.title ?? body;
  } catch {
    return body || `Sorğu alınmadı (${response.status}).`;
  }
}

export async function getCsrfToken() {
  if (csrfToken) return csrfToken;
  const response = await fetch(`${apiBaseUrl}/auth/csrf`, { credentials: 'include' });
  if (!response.ok) throw new Error(await readError(response));
  csrfToken = ((await response.json()) as CsrfResponse).requestToken;
  return csrfToken;
}

export async function authRequest<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  const headers = new Headers();
  const requiresCsrf = !['GET', 'HEAD', 'OPTIONS'].includes(method);
  if (body !== undefined) headers.set('Content-Type', 'application/json');
  if (requiresCsrf) headers.set('X-CSRF-TOKEN', await getCsrfToken());
  const request = () => fetch(`${apiBaseUrl}${path}`, {
    method,
    headers,
    credentials: 'include',
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  let response = await request();
  if (requiresCsrf && response.status === 400 &&
      (await response.clone().text()).includes('Təhlükəsizlik tokeni etibarsızdır.')) {
    csrfToken = null;
    headers.set('X-CSRF-TOKEN', await getCsrfToken());
    response = await request();
  }
  if (!response.ok) throw new Error(await readError(response));
  const responseBody = await response.text();
  if (!responseBody.trim()) return undefined as T;
  return JSON.parse(responseBody) as T;
}

export const getCurrentUser = () => authRequest<AuthUser>('/auth/me');
export const getAuthProviders = () => authRequest<ProviderResponse>('/auth/providers');
export async function signIn(email: string, password: string) {
  const user = await authRequest<AuthUser>('/auth/login', 'POST', { email, password });
  csrfToken = null;
  return user;
}

export async function register(displayName: string, email: string, password: string) {
  const user = await authRequest<AuthUser>('/auth/register', 'POST', { displayName, email, password });
  csrfToken = null;
  return user;
}

export async function signOut() {
  await authRequest<void>('/auth/logout', 'POST');
  csrfToken = null;
}
export const startGoogleSignIn = () => { window.location.assign(`${apiBaseUrl}/auth/google`); };
