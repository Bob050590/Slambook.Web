'use client';
import { useEffect, useRef, useState } from 'react';
import { useParams } from 'next/navigation';
import Link from 'next/link';
import { api, ApiError, type PublicBook } from '../../../lib/api';
import { AppChrome, PageHeading } from '../../../components/AppChrome';
import ShareBook from '../../../components/ShareBook';
import ReportForm from '../../../components/ReportForm';

export default function AnswerClient() {
  const { slug } = useParams<{ slug: string }>();
  const [book, setBook] = useState<PublicBook | null>(null);
  const [answers, setAnswers] = useState<Record<string, string>>({});
  const [name, setName] = useState(''); const [anonymous, setAnonymous] = useState(true);
  const [error, setError] = useState(''); const [loadError, setLoadError] = useState('');
  const [done, setDone] = useState(false); const [busy, setBusy] = useState(false);
  const [adult, setAdult] = useState(false);
  const [reload, setReload] = useState(0); const retryKey = useRef('');
  useEffect(() => {
    const controller = new AbortController(); setBook(null); setLoadError(''); setDone(false); setAnswers({}); retryKey.current = '';
    api<PublicBook>(`public/books/${encodeURIComponent(slug)}`, { signal: controller.signal }).then(setBook).catch(e => {
      if (!controller.signal.aborted) setLoadError(e instanceof ApiError && e.status === 404 ? 'This SlamBook is unavailable. It may have been closed or the link may be incorrect.' : e.message);
    });
    return () => controller.abort();
  }, [slug, reload]);
  useEffect(() => { if (done) document.getElementById('submission-success')?.focus(); }, [done]);
  async function submit() {
    if (!book) return;
    setBusy(true); setError(''); retryKey.current ||= crypto.randomUUID();
    try {
      await api(`public/books/${encodeURIComponent(slug)}/submissions`, { method: 'POST', headers: { 'Idempotency-Key': retryKey.current }, data: {
        version: book.version, agree18: adult, identityMode: anonymous ? 'anonymous' : 'named', displayName: anonymous ? null : name,
        answers: book.questions.map(q => ({ questionId: q.id, value: answers[q.id] ?? '' })),
      } }); setDone(true);
    } catch (e) { setError(e instanceof Error ? e.message : 'Could not submit. Please try again.'); } finally { setBusy(false); }
  }
  function edited() { retryKey.current = ''; }
  return <AppChrome wide>{done ? <div className="card success-card"><span className="success-symbol" aria-hidden="true">✳</span><div id="submission-success" tabIndex={-1}><PageHeading eyebrow="Good energy delivered" title="You’re part of the lore.">Your answers are saved. Now it’s your friends’ turn.</PageHeading></div><Link className="btn" href={`/create?template=${book?.theme === 'lavender' ? 'real' : book?.theme === 'lime' ? 'chaos' : 'besties'}`}>Create my SlamBook →</Link><p className="small">Keep this vibe. Make it your own.</p></div> : loadError ? <div className="card"><h1>Where did the lore go?</h1><p role="alert">{loadError}</p><button className="btn secondary" onClick={() => setReload(r => r + 1)}>Try again</button></div> : book ? <>
    <div className={`answer-banner theme-${book.theme}`}><PageHeading eyebrow={`${book.creatorDisplayName}'s friendship files`} title={book.title}>A little honest. A little iconic. Your answers make the story.</PageHeading></div>
    <div className="answer-layout"><div><form className="card" onSubmit={e => { e.preventDefault(); submit(); }}><fieldset disabled={busy}><legend>How would you like to answer?</legend><div className="actions identity-options"><label><input type="radio" name="identity" checked={anonymous} onChange={() => { setAnonymous(true); edited(); }} /> Anonymous</label><label><input type="radio" name="identity" checked={!anonymous} onChange={() => { setAnonymous(false); edited(); }} /> With my name</label></div>
      {!anonymous && <><label htmlFor="respondent">Your display name</label><input id="respondent" className="field" autoFocus placeholder="e.g. Priya" maxLength={60} required value={name} onChange={e => { setName(e.target.value); edited(); }} /></>}
      <p className="small">{anonymous ? 'No name is stored with your answers. The words you write may still identify you.' : 'Your name is self-reported and is not verified.'} The creator can read your answers privately. A safety cookie helps limit spam and block browsers; it does not reveal your name to the creator. Reported content may be reviewed by moderators.</p>
      <label className="check-row"><input type="checkbox" required checked={adult} onChange={e => setAdult(e.target.checked)} /> I am at least 18 and agree to the <Link href="/terms">terms</Link> and <Link href="/community">community rules</Link>.</label><p className="small"><Link href="/privacy">Read the privacy notice</Link> before submitting.</p>
      {book.questions.map((q, i) => <div key={q.id}><label htmlFor={`answer-${q.id}`}>{i + 1}. {q.text}</label><textarea id={`answer-${q.id}`} className="field" rows={3} maxLength={1000} required value={answers[q.id] ?? ''} onChange={e => { setAnswers(a => ({ ...a, [q.id]: e.target.value })); edited(); }} aria-describedby={`count-${q.id}`} /><small className="answer-count" id={`count-${q.id}`}>{(answers[q.id] ?? '').length}/1000 · Required</small></div>)}
      {error && <p role="alert">{error}</p>}<button className="btn" disabled={busy || !adult || (!anonymous && !name.trim()) || book.questions.some(q => !answers[q.id]?.trim())}>{busy ? 'Sending…' : 'Send answers 💌'}</button>
    </fieldset></form><ShareBook slug={book.slug} title={book.title} /><ReportForm endpoint={`public/books/${book.slug}/reports`} /></div><aside className="answer-aside"><span aria-hidden="true">✳</span><h2>Be real.<br />Be kind.<br />Be you.</h2><p>No account needed to answer. Your words make someone’s day.</p></aside></div>
  </> : <div className="loading-state" role="status">Loading your friendship files…<div className="loading-bar" /><div className="loading-bar" /></div>}</AppChrome>;
}
