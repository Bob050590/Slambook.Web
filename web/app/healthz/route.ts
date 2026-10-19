export const dynamic = 'force-dynamic';
export async function GET() {
  try {
    const upstream = await fetch(`${process.env.SLAMBOOK_API_URL ?? 'http://127.0.0.1:5100'}/health/ready`, { cache: 'no-store', signal: AbortSignal.timeout(3000) });
    return Response.json({ status: upstream.ok ? 'ready' : 'unavailable' }, { status: upstream.ok ? 200 : 503, headers: { 'Cache-Control': 'no-store' } });
  } catch { return Response.json({ status: 'unavailable' }, { status: 503, headers: { 'Cache-Control': 'no-store' } }); }
}
