'use client';
import Link from 'next/link';
import { useEffect, useRef, useState } from 'react';
import { useRouter } from 'next/navigation';
import { api, type Creator } from '../lib/api';
import { AppChrome, PageHeading } from './AppChrome';

export function AccountSettings() {
  const router = useRouter(); const [user, setUser] = useState<Creator | null>(null); const [password, setPassword] = useState('');
  const [loading, setLoading] = useState(true);
  const [adult, setAdult] = useState(false); const [busy, setBusy] = useState(false); const [error, setError] = useState(''); const [notice, setNotice] = useState('');
  useEffect(() => { api<Creator>('auth/me').then(setUser).catch(e => setError(e.message)).finally(() => setLoading(false)); }, []);
  async function run(action: () => Promise<void>) { setBusy(true); setError(''); setNotice(''); try { await action(); } catch (e) { setError(e instanceof Error ? e.message : 'Please try again.'); } finally { setBusy(false); } }
  return <AppChrome><PageHeading eyebrow="Your account" title="Your space. Your choices.">Manage verification and delete your account.</PageHeading>{error && <p role="alert">{error}</p>}<p role="status">{notice}</p>{loading ? <p role="status">Loading your account…</p> : !user ? <Link href="/login">Sign in to manage your account</Link> : <>
    <section className="card"><h2>{user.displayName}</h2><p>{user.email}</p><p>Email: {user.emailConfirmed ? 'Verified' : 'Not verified'}</p>{!user.emailConfirmed && <button className="btn secondary" disabled={busy} onClick={() => run(async () => { await api('auth/request-email', { method: 'POST', data: { email: user.email, action: 'verify' } }); setNotice('If eligible, a verification email will arrive shortly.'); })}>Send verification email</button>}
      {!user.adultConfirmed && <form onSubmit={e => { e.preventDefault(); run(async () => { await api('auth/confirm-adult', { method: 'POST', data: { agree18: adult } }); setUser({ ...user, adultConfirmed: true }); setNotice('Age confirmation saved.'); }); }}><label className="check-row"><input type="checkbox" required checked={adult} onChange={e => setAdult(e.target.checked)} /> I am at least 18 and agree to the <Link href="/community">community rules</Link>.</label><button className="btn secondary" disabled={busy || !adult}>Save age confirmation</button></form>}
      {user.isModerator && <p><Link href="/moderation">Open moderation queue</Link></p>}<p><Link href="/account/recover">Reset your password by email</Link></p><p className="small">Account ID: {user.id}</p>
    </section><section className="card"><h2>Delete account</h2><p>This permanently removes your account, books, answers received, queued emails, and reports on your books. Existing backups may retain data until they expire.</p><form onSubmit={e => { e.preventDefault(); if (!confirm('Permanently delete your account and all its books and replies?')) return; run(async () => { await api('auth/account', { method: 'DELETE', data: { password } }); router.replace('/'); }); }}><label htmlFor="delete-password">Current password</label><input className="field" id="delete-password" type="password" autoComplete="current-password" required maxLength={128} value={password} onChange={e => setPassword(e.target.value)} /><button className="btn secondary" disabled={busy || !password}>Permanently delete my account</button></form></section>
  </>}</AppChrome>;
}

export function EmailAction({ action }: { action: 'verify' | 'reset' | 'recover' }) {
  const [email, setEmail] = useState(''); const [password, setPassword] = useState(''); const [kind, setKind] = useState('reset');
  const [token, setToken] = useState<{ userId: string; token: string } | null>(null); const [busy, setBusy] = useState(false); const [done, setDone] = useState(false); const [error, setError] = useState('');
  const tokenRead = useRef(false);
  useEffect(() => { if (action !== 'recover' && !tokenRead.current) { tokenRead.current = true; const values = new URLSearchParams(location.hash.slice(1)); setToken({ userId: values.get('userId') ?? '', token: values.get('token') ?? '' }); history.replaceState(null, '', location.pathname); } }, [action]);
  return <AppChrome><PageHeading eyebrow="Account help" title={action === 'verify' ? 'Verify your email.' : action === 'reset' ? 'A fresh start.' : 'Back to your people.'}>Email links expire after two hours. Never share your link.</PageHeading>
    {done ? <div className="card" role="status"><p>{action === 'recover' ? 'If your account is eligible, an email will arrive shortly. Check spam too. You can request another email after five minutes.' : action === 'verify' ? 'Email verified. You can now sign in.' : 'Password updated. Sign in with your new password.'}</p><Link className="btn" href="/login">Go to sign in</Link></div> : <form className="card" onSubmit={async e => {
      e.preventDefault(); setBusy(true); setError('');
      try { await api(action === 'recover' ? 'auth/request-email' : action === 'verify' ? 'auth/confirm-email' : 'auth/reset-password', { method: 'POST', data: action === 'recover' ? { email, action: kind } : { ...token, password: action === 'reset' ? password : undefined } }); setDone(true); }
      catch (e) { setError(e instanceof Error ? e.message : 'Please try again.'); } finally { setBusy(false); }
    }}><fieldset disabled={busy}>
      {action === 'recover' ? <><label htmlFor="email-action">What do you need?</label><select className="field" id="email-action" value={kind} onChange={e => setKind(e.target.value)}><option value="reset">Reset password</option><option value="verify">Resend verification email</option></select><label htmlFor="recovery-email">Account email</label><input className="field" id="recovery-email" type="email" autoComplete="email" required maxLength={254} value={email} onChange={e => setEmail(e.target.value)} /></> : !token?.token || !token.userId ? <p role="alert">This link is incomplete. <Link href="/account/recover">Request a new email.</Link></p> : action === 'reset' ? <><label htmlFor="new-password">New password</label><input className="field" id="new-password" type="password" autoComplete="new-password" required minLength={12} maxLength={128} value={password} onChange={e => setPassword(e.target.value)} /><p className="small">12–128 characters including uppercase, lowercase and a number.</p></> : <p>Confirm that this is your email address. You will sign in separately afterward.</p>}
      {error && <p role="alert">{error}</p>}<button className="btn" disabled={busy || (action !== 'recover' && (!token?.token || !token.userId))}>{busy ? 'Please wait…' : action === 'recover' ? 'Send email' : action === 'verify' ? 'Verify my email' : 'Save new password'}</button>
    </fieldset></form>}<p>Need help? <a href="mailto:bobby050590@gmail.com">Contact support</a>.</p>
  </AppChrome>;
}
