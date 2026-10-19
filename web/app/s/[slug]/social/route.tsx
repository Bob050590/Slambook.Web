import { ImageResponse } from 'next/og';
import { publicBook } from '../../../../lib/public-book';
import { themes } from '../../../../lib/design';

export const dynamic = 'force-dynamic';
export async function GET(_request: Request, { params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params;
  try {
    const book = await publicBook(slug);
    if (!book) return new Response('Book unavailable', { status: 404, headers: { 'Cache-Control': 'no-store' } });
    return new ImageResponse(<div style={{ display: 'flex', flexDirection: 'column', justifyContent: 'space-between', width: '100%', height: '100%', padding: '70px', background: themes.find(t => t.id === book.theme)?.color ?? '#FF4FA0', color: '#24152F', fontFamily: 'sans-serif' }}>
      <div style={{ display: 'flex', fontSize: 44, fontWeight: 800 }}>slambook ✳</div>
      <div style={{ display: 'flex', flexDirection: 'column' }}><div style={{ display: 'flex', fontSize: 28, marginBottom: 20 }}>{book.creatorDisplayName}&apos;s friendship files</div><div style={{ display: 'flex', fontSize: book.title.length > 70 ? 48 : 68, fontWeight: 800, lineHeight: 1.1, wordBreak: 'break-word' }}>{book.title}</div></div>
      <div style={{ display: 'flex', fontSize: 26 }}>{book.questions.length} questions. Be part of the lore. ↗</div>
    </div>, { width: 1200, height: 630, headers: { 'Cache-Control': 'no-store' } });
  } catch { return new Response('Preview temporarily unavailable', { status: 503, headers: { 'Cache-Control': 'no-store' } }); }
}
