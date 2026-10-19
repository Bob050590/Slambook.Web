import 'server-only';
import { cache } from 'react';
import type { PublicBook } from './api';

export const publicOrigin = () => new URL(process.env.SLAMBOOK_PUBLIC_URL ?? 'http://localhost:3000');
// Deliberately unauthenticated. Never forward creator cookies into social preview requests.
export const publicBook = cache(async (slug: string): Promise<PublicBook | null> => {
  if (!/^[a-f0-9]{24}$/.test(slug)) return null;
  const response = await fetch(`${process.env.SLAMBOOK_API_URL ?? 'http://127.0.0.1:5100'}/api/v1/public/books/${slug}`, { cache: 'no-store', signal: AbortSignal.timeout(8000) });
  if (response.status === 404) return null;
  if (!response.ok) throw new Error('The book service is temporarily unavailable.');
  return response.json();
});
