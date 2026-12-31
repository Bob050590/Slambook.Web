'use client';
import Link from 'next/link';
import { useEffect, useState } from 'react';
import { useRouter } from 'next/navigation';
import BookFields, { defaults, validDraft, type BookDraft } from '../../components/BookFields';
import { api, ApiError, type Book, type Creator } from '../../lib/api';
import { AppChrome, PageHeading } from '../../components/AppChrome';
import { templates } from '../../lib/design';

export default function Create() {
  const router = useRouter();
  const [draft, setDraft] = useState<BookDraft>({ creatorDisplayName: '', title: 'How well do you know me?', questions: defaults, theme: 'pink' });
  const [step, setStep] = useState<'templates' | 'editor'>('templates');
  const [ready, setReady] = useState(false); const [busy, setBusy] = useState(false); const [error, setError] = useState('');
  const [saved, setSaved] = useState<Book | null>(null);
  const [publishFailed, setPublishFailed] = useState(false);
  useEffect(() => { if (ready && step === 'editor') document.getElementById('book-name')?.focus(); }, [ready, step]);
  useEffect(() => {
    const controller = new AbortController();
    const inspiration = new URLSearchParams(location.search).get('template');
    const template = templates.find(t => t.id === inspiration);
    if (template) { setDraft(d => ({ ...d, theme: template.theme, questions: [...template.questions] })); setStep('editor'); }
    api<Creator>('auth/me', { signal: controller.signal }).then(user => { setDraft(d => ({ ...d, creatorDisplayName: user.displayName })); setReady(true); })
      .catch(e => { if (controller.signal.aborted) return; if (e instanceof ApiError && e.status === 401) router.replace(`/login?next=${encodeURIComponent('/create' + (template ? `?template=${template.id}` : ''))}`); else setError(e.message); });
    return () => controller.abort();
  }, [router]);
  async function submit(publish: boolean) {
    setError(''); setPublishFailed(false); setBusy(true);
    try {
      const book = saved ?? await api<Book>('books', { method: 'POST', data: draft });
      setSaved(book);
      if (publish) {
        const published = await api<Book>(`books/${book.id}/publish`, { method: 'POST', data: { version: book.version } });
        router.push(`/books?selected=${published.id}`);
      } else router.push('/books');
    } catch (e) { if (publish) setPublishFailed(true); setError(e instanceof Error ? e.message : 'Could not save. Try again.'); } finally { setBusy(false); }
  }
  return <AppChrome wide><Link href="/books">← My books</Link><PageHeading eyebrow="Your friendship files start here" title="Make it yours.">Pick your energy. Ask the good questions. Let your friends do the rest.</PageHeading>{error && <p role="alert">{error}</p>}
    {!ready ? <p role="status">{error ? 'Could not load your account. Refresh to retry.' : 'Checking your session…'}</p> : saved && publishFailed && !busy ? <div className="card"><h2>Your draft is saved.</h2><p>Publishing did not finish. Retry or manage your saved draft.</p><button className="btn" disabled={busy} onClick={() => submit(true)}>Retry publishing</button> <Link href="/books">Manage drafts</Link></div> :
      <><nav className="step-nav" aria-label="Create steps"><button aria-current={step === 'templates' ? 'step' : undefined} onClick={() => setStep('templates')}>01 / Pick a vibe</button><button aria-current={step === 'editor' ? 'step' : undefined} onClick={() => setStep('editor')}>02 / Make it yours</button></nav>{step === 'templates' ? <section className="template-step"><h2>What’s your energy?</h2><p>Selecting a template replaces the questions in your current draft.</p><div className="template-grid">{templates.map(template => <button key={template.id} className={`template-tile theme-${template.theme}`} onClick={() => { setDraft(d => ({ ...d, theme: template.theme, questions: [...template.questions] })); setStep('editor'); }}><span className="template-symbol" aria-hidden="true">{template.emoji}</span><h3>{template.title}</h3><p>{template.description}</p><small>3 questions · Use template ↗</small></button>)}</div><div className="actions"><button className="btn secondary" onClick={() => setStep('editor')}>Use my own questions →</button></div></section> : <form className="card editor-form" onSubmit={e => { e.preventDefault(); submit(true); }}><fieldset disabled={busy}><BookFields value={draft} onChange={setDraft} /><p className="small">Your book is saved to your account. Publishing creates a share link and locks the questions so replies always match.</p><div className="actions"><button type="button" className="btn secondary" disabled={busy || !validDraft(draft)} onClick={() => submit(false)}>Save draft</button><button className="btn" disabled={busy || !validDraft(draft)}>{busy ? 'Saving…' : 'Create my link →'}</button></div></fieldset></form>}</>}
  </AppChrome>;
}
