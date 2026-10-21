import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { publicBook, publicOrigin } from '../../../lib/public-book';
import AnswerClient from './AnswerClient';

export const dynamic = 'force-dynamic';
export async function generateMetadata({ params }: { params: Promise<{ slug: string }> }): Promise<Metadata> {
  const { slug } = await params;
  const book = await publicBook(slug).catch(() => null);
  if (!book) return { title: 'SlamBook unavailable · Slamy', description: 'This friendship book is unavailable.', robots: { index: false, follow: false } };
  const url = new URL(`/s/${slug}`, publicOrigin()).toString();
  const image = new URL(`/s/${slug}/social`, publicOrigin()).toString();
  const description = `Be part of ${book.creatorDisplayName}'s friendship lore. ${book.questions.length} questions. No account needed to answer.`;
  return { title: `${book.title} · Slamy`, description, alternates: { canonical: url }, robots: { index: false, follow: false }, openGraph: { title: book.title, description, url, siteName: 'Slamy', type: 'website', images: [{ url: image, width: 1200, height: 630, alt: `${book.creatorDisplayName}'s SlamBook on Slamy` }] }, twitter: { card: 'summary_large_image', title: book.title, description, images: [image] } };
}
export default async function PublicBookPage({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params;
  const result = await publicBook(slug).then(book => ({ book, available: true })).catch(() => ({ book: null, available: false }));
  if (result.available && !result.book) notFound();
  return <AnswerClient />;
}