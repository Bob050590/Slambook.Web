export type Creator = { id: string; displayName: string; email: string; emailConfirmed: boolean; adultConfirmed: boolean; isModerator: boolean };
export type Question = { id: string; text: string; order: number; required: boolean };
export type Book = { id: string; creatorDisplayName: string; title: string; theme: 'pink' | 'lavender' | 'lime'; status: 'draft' | 'published' | 'closed'; slug: string | null; version: number; questions: Question[] };
export type PublicBook = Pick<Book, 'creatorDisplayName' | 'title' | 'version' | 'questions' | 'theme'> & { slug: string };
export type Reply = { id: string; displayName: string | null; createdAt: string; answers: { questionId: string; value: string }[] };
export type Page<T> = { items: T[]; page: number; hasMore: boolean };

export class ApiError extends Error {
  constructor(public status: number, message: string) { super(message); }
}
async function read<T>(response: Response): Promise<T> {
  if (!response.ok) {
    const problem = await response.json().catch(() => ({}));
    throw new ApiError(response.status, problem.title ?? (response.status === 401 ? 'Please sign in to continue.' : 'Could not complete the request. Try again.'));
  }
  // Some successful operations (204 deletion, 202 report acknowledgement) have no JSON body.
  const body = await response.text();
  return body ? JSON.parse(body) as T : undefined as T;
}
export async function api<T>(path: string, options: { method?: string; data?: unknown; headers?: Record<string, string>; signal?: AbortSignal } = {}): Promise<T> {
  const method = options.method ?? 'GET';
  const headers = new Headers(options.headers);
  if (method !== 'GET') {
    // Refresh after sign-in/sign-out because anti-forgery tokens bind to the current identity.
    const csrf = await read<{ token: string }>(await fetch('/api/v1/auth/csrf', { cache: 'no-store', credentials: 'same-origin' }));
    headers.set('X-CSRF-TOKEN', csrf.token);
    headers.set('Content-Type', 'application/json');
  }
  return read<T>(await fetch(`/api/v1/${path}`, {
    method, headers, body: options.data === undefined ? undefined : JSON.stringify(options.data),
    credentials: 'same-origin', cache: 'no-store', signal: options.signal,
  }));
}
