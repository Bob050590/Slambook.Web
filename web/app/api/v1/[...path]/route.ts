import { NextRequest, NextResponse } from 'next/server';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';
const limit = 32_768;

async function proxy(req: NextRequest, context: { params: Promise<{ path: string[] }> }) {
  const { path } = await context.params;
  if (!path.every(part => /^[a-zA-Z0-9-]+$/.test(part))) return NextResponse.json({ title: 'Invalid path.' }, { status: 400 });
  // TLS can terminate at the hosting proxy. Trust the configured origin, never a client-supplied forwarded header.
  const allowedOrigin = new URL(process.env.SLAMBOOK_PUBLIC_URL ?? req.nextUrl.origin).origin;
  if (req.method !== 'GET' && req.headers.get('origin') && req.headers.get('origin') !== allowedOrigin)
    return NextResponse.json({ title: 'Request origin is not allowed.' }, { status: 403 });
  const headers = new Headers();
  // Generate this from our configured public origin, not an incoming forwarding header.
  headers.set('X-Forwarded-Proto', new URL(allowedOrigin).protocol.slice(0, -1));
  for (const name of ['cookie', 'content-type', 'x-csrf-token', 'idempotency-key']) {
    const value = req.headers.get(name); if (value) headers.set(name, value);
  }
  let body: Uint8Array | undefined;
  if (req.body && req.method !== 'GET') {
    const reader = req.body.getReader(); const chunks: Uint8Array[] = []; let size = 0;
    while (true) {
      const { done, value } = await reader.read(); if (done) break;
      size += value.length;
      if (size > limit) { await reader.cancel(); return NextResponse.json({ title: 'Request is too large.' }, { status: 413 }); }
      chunks.push(value);
    }
    body = new Uint8Array(size); let offset = 0;
    for (const chunk of chunks) { body.set(chunk, offset); offset += chunk.length; }
  }
  try {
    const base = process.env.SLAMBOOK_API_URL ?? 'http://127.0.0.1:5100';
    const upstream = await fetch(`${base}/api/v1/${path.join('/')}${req.nextUrl.search}`, {
      method: req.method, headers, body: body as BodyInit | undefined, redirect: 'manual', cache: 'no-store', signal: AbortSignal.timeout(15_000),
    });
    const responseHeaders = new Headers({ 'Cache-Control': 'no-store' });
    responseHeaders.set('Content-Type', upstream.headers.get('content-type') ?? 'application/json');
    for (const cookie of upstream.headers.getSetCookie()) responseHeaders.append('Set-Cookie', cookie);
    return new Response(upstream.status === 204 ? null : await upstream.arrayBuffer(), { status: upstream.status, headers: responseHeaders });
  } catch {
    return NextResponse.json({ title: 'The SlamBook API is unavailable. Try again shortly.' }, { status: 502, headers: { 'Cache-Control': 'no-store' } });
  }
}
export { proxy as GET, proxy as POST, proxy as PATCH, proxy as DELETE };
