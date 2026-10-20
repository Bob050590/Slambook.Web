'use client';
import { useId, useState } from 'react';
import { api } from '../lib/api';

export default function ReportForm({ endpoint, response = false }: { endpoint: string; response?: boolean }) {
  const id = useId(); const [reason, setReason] = useState('harassment'); const [details, setDetails] = useState('');
  const [block, setBlock] = useState(true); const [busy, setBusy] = useState(false); const [done, setDone] = useState(false); const [error, setError] = useState('');
  return <details className="safety-panel"><summary>{response ? 'Report response / block browser' : 'Report this SlamBook'}</summary>
    {done ? <p role="status">Report received for moderator review.{response && block ? ' When available, the sending browser’s safety identifier is blocked from further answers to this book. Older answers may not have an identifier.' : ''}</p> : <form onSubmit={async e => {
      e.preventDefault(); setBusy(true); setError('');
      try { await api(endpoint, { method: 'POST', data: { reason, details, blockBrowser: response && block } }); setDone(true); }
      catch (e) { setError(e instanceof Error ? e.message : 'Could not send report.'); } finally { setBusy(false); }
    }}><fieldset disabled={busy}><label htmlFor={`${id}-reason`}>Reason for reporting</label><select id={`${id}-reason`} className="field" value={reason} onChange={e => setReason(e.target.value)}>
      <option value="harassment">Harassment or bullying</option><option value="hate">Hate or threats</option><option value="sexual-content">Sexual content</option><option value="personal-information">Private personal information</option><option value="spam">Spam</option><option value="other">Something else</option>
    </select><label htmlFor={`${id}-details`}>Details (optional)</label><textarea id={`${id}-details`} className="field" maxLength={1000} rows={3} value={details} onChange={e => setDetails(e.target.value)} />
      {response && <label className="check-row"><input type="checkbox" checked={block} onChange={e => setBlock(e.target.checked)} /> Also block this browser from answering this book</label>}
      <p className="small">Reports include reported content for moderator review, retained for up to 30 days. Browser blocking can be bypassed by clearing cookies or switching browsers. For urgent danger, contact local emergency services.</p>
      {error && <p role="alert">{error}</p>}<button className="btn secondary" disabled={busy}>{busy ? 'Sending report…' : 'Send report'}</button>
    </fieldset></form>}
  </details>;
}
