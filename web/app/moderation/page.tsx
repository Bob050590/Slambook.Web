'use client';
import { useEffect, useState } from 'react';
import { AppChrome, PageHeading } from '../../components/AppChrome';
import { api, type Page } from '../../lib/api';
type Report = { id: string; bookId: string; submissionId: string | null; reason: string; details: string; evidence: string; createdAt: string; action: string | null; reviewNote: string | null };
function Review({ report, resolved, onSaved }: { report: Report; resolved: boolean; onSaved: () => void }) {
  const [action, setAction] = useState('dismiss'); const [note, setNote] = useState(''); const [busy, setBusy] = useState(false); const [error, setError] = useState('');
  return <article className="card"><h2>{report.reason.replaceAll('-', ' ')}</h2><p className="small">{new Date(report.createdAt).toLocaleString()} · Book {report.bookId}</p><p>{report.details || 'No additional details.'}</p><details><summary>Reported content (private moderation evidence)</summary><pre className="evidence">{report.evidence}</pre></details>
    {resolved ? <p>Action: {report.action}. Review note: {report.reviewNote}</p> : <form onSubmit={async e => {
      e.preventDefault(); setBusy(true); setError('');
      try { await api(`moderation/reports/${report.id}/resolve`, { method: 'POST', data: { action, note } }); onSaved(); }
      catch (e) { setError(e instanceof Error ? e.message : 'Could not review report.'); } finally { setBusy(false); }
    }}><fieldset disabled={busy}><label htmlFor={`action-${report.id}`}>Moderation action</label><select className="field" id={`action-${report.id}`} value={action} onChange={e => setAction(e.target.value)}><option value="dismiss">Dismiss report</option><option value="close-book">Close book and public link</option>{report.submissionId && <option value="remove-response">Permanently remove response</option>}</select>
      <label htmlFor={`note-${report.id}`}>Reason for your decision</label><textarea className="field" id={`note-${report.id}`} required maxLength={1000} value={note} onChange={e => setNote(e.target.value)} />{error && <p role="alert">{error}</p>}<button className="btn" disabled={busy || !note.trim()}>{busy ? 'Saving…' : 'Record decision'}</button>
    </fieldset></form>}
  </article>;
}
export default function ModerationPage() {
  const [result, setResult] = useState<Page<Report> | null>(null); const [page, setPage] = useState(1); const [status, setStatus] = useState('pending'); const [revision, setRevision] = useState(0); const [error, setError] = useState('');
  useEffect(() => { const controller = new AbortController(); setResult(null); setError(''); api<Page<Report>>(`moderation/reports?page=${page}&status=${status}`, { signal: controller.signal }).then(setResult).catch(e => { if (!controller.signal.aborted) setError(e.message); }); return () => controller.abort(); }, [page, status, revision]);
  return <AppChrome><PageHeading eyebrow="Restricted moderator space" title="Keep the good energy.">Review reported content and record each decision. Only configured moderator accounts can access this queue.</PageHeading><label htmlFor="report-status">Report status</label><select id="report-status" className="field" value={status} onChange={e => { setStatus(e.target.value); setPage(1); }}><option value="pending">Pending</option><option value="resolved">Resolved</option></select>
    {error ? <div role="alert"><p>{error}</p><button className="btn secondary" onClick={() => setRevision(n => n + 1)}>Retry</button></div> : !result ? <p role="status">Loading reports…</p> : <>{!result.items.length && <p>No {status} reports.</p>}{result.items.map(report => <Review key={report.id} report={report} resolved={status === 'resolved'} onSaved={() => setRevision(n => n + 1)} />)}<div className="actions"><button className="btn secondary" disabled={page <= 1} onClick={() => setPage(p => p - 1)}>Previous reports</button><button className="btn secondary" disabled={!result.hasMore} onClick={() => setPage(p => p + 1)}>Next reports</button></div></>}
  </AppChrome>;
}
