'use client';
import Link from 'next/link';
import { useEffect, useState } from 'react';
import { useRouter } from 'next/navigation';
import { AppChrome, PageHeading } from '../../components/AppChrome';
import ShareBook from '../../components/ShareBook';
import ResultCardDialog from '../../components/ResultCardDialog';
import ReportForm from '../../components/ReportForm';
import BookFields, { validDraft, type BookDraft } from '../../components/BookFields';
import { api, ApiError, type Book, type Page, type Reply } from '../../lib/api';

function DraftEditor({ book, onSaved }: { book: Book; onSaved: () => Promise<void> }) {
  const [draft, setDraft] = useState<BookDraft>({ creatorDisplayName: book.creatorDisplayName, title: book.title, questions: book.questions.map(q => q.text), theme: book.theme });
  const [busy, setBusy] = useState(false); const [error, setError] = useState('');
  return <form onSubmit={async e => {
    e.preventDefault(); setBusy(true); setError('');
    try { await api(`books/${book.id}`, { method: 'PATCH', data: { ...draft, version: book.version } }); await onSaved(); }
    catch (e) { setError(e instanceof Error ? e.message : 'Could not save.'); } finally { setBusy(false); }
  }}><fieldset disabled={busy}><BookFields value={draft} onChange={setDraft} prefix={book.id} />{error && <p role="alert">{error}</p>}<div className="actions"><button className="btn" disabled={busy || !validDraft(draft)}>{busy ? 'Saving…' : 'Save changes'}</button></div></fieldset></form>;
}

export default function BooksPage() {
  const router = useRouter();
  const [books, setBooks] = useState<Page<Book> | null>(null); const [selected, setSelected] = useState<Book | null>(null);
  const [replies, setReplies] = useState<Page<Reply> | null>(null); const [replyPage, setReplyPage] = useState(1);
  const [error, setError] = useState(''); const [replyError, setReplyError] = useState(''); const [notice, setNotice] = useState(''); const [busy, setBusy] = useState(false);
  async function load(page = 1) {
    setError('');
    try {
      const result = await api<Page<Book>>(`books?page=${page}`); setBooks(result);
      setSelected(current => {
        const id = current?.id ?? new URLSearchParams(location.search).get('selected');
        return result.items.find(b => b.id === id) ?? result.items[0] ?? null;
      });
    } catch (e) { if (e instanceof ApiError && e.status === 401) router.replace('/login'); else setError(e instanceof Error ? e.message : 'Could not load books.'); }
  }
  useEffect(() => { load(); /* Only initial load; refresh/actions explicitly reload. */ }, []); // eslint-disable-line react-hooks/exhaustive-deps
  useEffect(() => {
    setReplyPage(1); setReplies(null); setReplyError('');
  }, [selected?.id]);
  useEffect(() => {
    if (!selected || selected.status === 'draft') return;
    const controller = new AbortController(); setReplies(null); setReplyError('');
    api<Page<Reply>>(`books/${selected.id}/responses?page=${replyPage}`, { signal: controller.signal }).then(setReplies)
      .catch(e => { if (!controller.signal.aborted) setReplyError(e.message); });
    return () => controller.abort();
  }, [selected, replyPage]);
  async function lifecycle(action: 'publish' | 'close') {
    if (!selected) return;
    if (action === 'close' && !confirm('Close this book? Its public link will stop accepting answers.')) return;
    setBusy(true); setError('');
    try { await api(`books/${selected.id}/${action}`, { method: 'POST', data: { version: selected.version } }); await load(books?.page); }
    catch (e) { setError(e instanceof Error ? e.message : 'Please try again.'); } finally { setBusy(false); }
  }
  return <AppChrome wide><nav className="actions"><Link href="/">SlamBook</Link><Link href="/create">+ New book</Link><button className="text-button" disabled={busy} onClick={async () => { setBusy(true); try { await api('auth/logout', { method: 'POST' }); router.replace('/login'); } catch (e) { setError(e instanceof Error ? e.message : 'Could not sign out.'); } finally { setBusy(false); } }}>Sign out</button></nav>
    <PageHeading eyebrow="Your private creator space" title="Your friendship files.">Your people. Their stories. Replies are private to your account. Content you report is shared with moderators.</PageHeading><div role="status">{notice}</div>{error && <div role="alert"><p>{error}</p><button className="btn secondary" onClick={() => load(books?.page)}>Reload books</button></div>}
    {!books ? !error && <p role="status">Loading your books…</p> : !books.items.length ? <div className="card"><h2>Your first story starts here.</h2><Link className="btn" href="/create">Create my SlamBook →</Link></div> : <>
      <div className="book-grid"><section aria-label="Your books" className="card"><h2>My books</h2><div className="stack">{books.items.map(book => <button key={book.id} className={`book-choice theme-${book.theme}`} aria-pressed={selected?.id === book.id} onClick={() => { setSelected(book); setNotice(''); }}><strong>{book.title}</strong><span>{book.status} · {book.questions.length} questions</span></button>)}</div><div className="actions"><button className="btn secondary" disabled={books.page <= 1} onClick={() => load(books.page - 1)}>Previous books</button><button className="btn secondary" disabled={!books.hasMore} onClick={() => load(books.page + 1)}>Next books</button></div></section>
      {selected && <section className="card" aria-label="Selected book"><h2>{selected.title}</h2><p>Status: {selected.status}</p>
        {selected.status === 'draft' ? <><DraftEditor key={`${selected.id}-${selected.version}`} book={selected} onSaved={() => load(books.page)} /><p className="small">Save changes before publishing. Published questions cannot be edited.</p><button className="btn secondary" disabled={busy} onClick={() => lifecycle('publish')}>Publish saved draft</button></> : <>
          {selected.status === 'published' && <><p><Link href={`/s/${selected.slug}`}>Open public book ↗</Link></p><ShareBook slug={selected.slug!} title={selected.title} /><button className="text-button" disabled={busy} onClick={() => lifecycle('close')}>Close book</button></>}          <h3>Private replies</h3>{replyError ? <div role="alert"><p>{replyError}</p><button className="btn secondary" onClick={() => setSelected({ ...selected })}>Retry replies</button></div> : !replies ? <p role="status">Loading replies…</p> : <>
            {!replies.items.length && <p>No replies yet. Share your book with a friend.</p>}{replies.items.map(reply => <article className="reply" key={reply.id}><h3>{reply.displayName ?? 'Anonymous'}</h3><p className="small">{new Date(reply.createdAt).toLocaleString()}</p>{selected.questions.map(question => <div key={question.id}><h4>{question.text}</h4><p>{reply.answers.find(a => a.questionId === question.id)?.value}</p></div>)}<button className="text-button" disabled={busy} onClick={async () => {
              if (!confirm('Delete this response permanently?')) return; setBusy(true); setReplyError('');
              try { await api(`books/${selected.id}/responses/${reply.id}`, { method: 'DELETE' }); setSelected({ ...selected }); }
              catch (e) { setReplyError(e instanceof Error ? e.message : 'Could not delete.'); } finally { setBusy(false); }
            }}>Delete response</button><ResultCardDialog book={selected} reply={reply} /><ReportForm endpoint={`books/${selected.id}/responses/${reply.id}/report`} response /></article>)}<div className="actions"><button className="btn secondary" disabled={replyPage <= 1} onClick={() => setReplyPage(p => p - 1)}>Previous replies</button><button className="btn secondary" disabled={!replies.hasMore} onClick={() => setReplyPage(p => p + 1)}>Next replies</button></div></>}
        </>}
        <button className="text-button" disabled={busy} onClick={async () => { if (!confirm('Permanently delete this book and all its replies?')) return; setBusy(true); setError(''); try { await api(`books/${selected.id}`, { method: 'DELETE' }); setSelected(null); history.replaceState(null, '', '/books'); await load(); } catch (e) { setError(e instanceof Error ? e.message : 'Could not delete book.'); } finally { setBusy(false); } }}>Permanently delete book</button>
      </section>}</div>
    </>}
  </AppChrome>;
}
