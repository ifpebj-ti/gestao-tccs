import Cookies from 'js-cookie';
import { jwtDecode } from 'jwt-decode';
import { env } from 'next-runtime-env';
import { decodeSessionIdentity } from '@/lib/session';

export async function apiFetch(url: string, options?: RequestInit): Promise<Response> {
  const api = env('NEXT_PUBLIC_API_URL')?.replace(/\/$/, '');
  if (!api || (url !== api && !url.startsWith(`${api}/`))) return fetch(url, options);

  const headers = new Headers(options?.headers);
  const authorization = headers.get('Authorization');
  if (authorization && !authorization.startsWith('Bearer ui.')) return fetch(url, options);

  headers.delete('Authorization');
  headers.set('X-Gradus-Browser', '1');
  const response = await fetch(url, { ...options, headers, credentials: 'include' });
  if (response.status === 401 && authorization && typeof window !== 'undefined') {
    Cookies.remove('token', { path: '/' });
    window.location.assign('/');
  }
  return response;
}

export function storeBrowserSession(session: string): boolean {
  if (!session.startsWith('ui.')) return false;
  try {
    const identity = decodeSessionIdentity(session);
    const { exp } = jwtDecode<{ exp?: number }>(session);
    if (!Number.isSafeInteger(Number(identity.userId)) || Number(identity.userId) <= 0 || !identity.roles.length ||
        typeof exp !== 'number' || !Number.isFinite(exp) || exp <= Date.now() / 1000) return false;
  } catch {
    return false;
  }
  // The browser cookie carries navigation data. The API sets the HttpOnly credential.
  Cookies.set('token', session, {
    expires: 8 / 24, path: '/', sameSite: 'lax', secure: window.location.protocol === 'https:'
  });
  return Cookies.get('token') === session;
}
