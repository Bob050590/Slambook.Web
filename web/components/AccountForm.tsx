'use client';
import Link from 'next/link';
import { useEffect, useState } from 'react';
import { useRouter } from 'next/navigation';
import { api } from '../lib/api';
import { AppChrome } from './AppChrome';

export default function AccountForm({ register = false }: { register?: boolean }) {
  const router = useRouter();
  const [displayName, setDisplayName] = useState(''); const [email, setEmail] = useState(''); const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(false); const [error, setError] = useState('');
  const [adult, setAdult] = useState(false); const [verification, setVerification] = useState(false);
  const [nextPath, setNextPath] = useState('/create');
  useEffect(() => { const next = new URLSearchParams(location.search).get('next'); if (next && /^\/create(?:\?template=(besties|real|chaos))?$/.test(next)) setNextPath(next); }, []);
  async function submit() {
    setBusy(true); setError('');
    try {
      const result = await api<{ requiresVerification?: boolean } | undefined>(`auth/${register ? 'register' : 'login'}`, { method: 'POST', data: { displayName, email, password, agree18: adult } });
      if (result?.requiresVerification) { setVerification(true); return; }
      const next = new URLSearchParams(location.search).get('next');
      router.replace(next && /^\/create(?:\?template=(besties|real|chaos))?$/.test(next) ? next : '/books');
    } catch (e) { setError(e instanceof Error ? e.message : 'Please try again.'); } finally { setBusy(false); }
  }
  return <AppChrome><div className="auth-heading"><span className="eyebrow">For your people</span><h1>{register ? 'Start your friendship files.' : 'Welcome back.'}</h1><p>Creators need an account. Friends can answer without one.</p></div><form className="card auth-form" onSubmit={e => { e.preventDefault(); submit(); }}>
    <fieldset disabled={busy}>
      {register && <><label htmlFor="display-name">Your name</label><input id="display-name" className="field" required maxLength={60} value={displayName} onChange={e => setDisplayName(e.target.value)} autoComplete="given-name" /></>}
      <label htmlFor="email">Email</label><input id="email" type="email" className="field" required maxLength={254} value={email} onChange={e => setEmail(e.target.value)} autoComplete="email" />
      <label htmlFor="password">Password</label><input id="password" type="password" className="field" required minLength={register ? 12 : undefined} maxLength={128} value={password} onChange={e => setPassword(e.target.value)} autoComplete={register ? 'new-password' : 'current-password'} aria-describedby={register ? 'password-help' : undefined} />
      {register && <><p id="password-help" className="small">12–128 characters, including uppercase, lowercase and a number.</p><label className="check-row"><input type="checkbox" required checked={adult} onChange={e => setAdult(e.target.checked)} /> I am at least 18 and agree to the <Link href="/terms">terms</Link> and <Link href="/community">community rules</Link>.</label><p className="small">Read how we handle your information in our <Link href="/privacy">privacy notice</Link>.</p></>}
      {verification && <p role="status">Account created. Check your email to verify it before signing in. <Link href="/account/recover">Resend verification email</Link></p>}
      {error && <p role="alert">{error}</p>}<button className="btn" disabled={busy || verification || (register && (!displayName.trim() || !adult))}>{busy ? 'Please wait…' : register ? 'Create account' : 'Sign in'}</button>
      {!register && <p><Link href="/account/recover">Forgot password or need a verification email?</Link></p>}
    </fieldset>
  </form><p>{register ? 'Already have an account?' : 'New here?'} <Link href={`${register ? '/login' : '/register'}?next=${encodeURIComponent(nextPath)}`}>{register ? 'Sign in' : 'Create an account'}</Link></p></AppChrome>;
}
