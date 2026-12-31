'use client';
import { useState } from 'react';

export default function ShareBook({ slug, title }: { slug: string; title: string }) {
  const [notice, setNotice] = useState(''); const [busy, setBusy] = useState(false);
  const copiedShareNotice = 'Share link copied. Paste it anywhere to share your book.';
  const url = () => `${location.origin}/s/${encodeURIComponent(slug)}`;
  async function copy() {
    try { await navigator.clipboard.writeText(url()); setNotice('Share link copied. Drop it in your story or group chat.'); }
    catch { setNotice(`Copy your share link: ${url()}`); }
  }
  async function share() {
    setBusy(true); setNotice('');
    try {
      if (navigator.share) { await navigator.share({ title, text: 'Be part of my friendship lore. Answer my SlamBook on Slamy!', url: url() }); setNotice('Share sheet opened.'); }
      else { await copy(); setNotice(copiedShareNotice); }
    } catch (e) {
      if (e instanceof Error && e.name === 'AbortError') setNotice('Sharing cancelled. Your link is ready whenever you are.');
      else { await copy(); setNotice(copiedShareNotice); }
    } finally { setBusy(false); }
  }
  return <section className="share-panel" aria-label="Share your SlamBook"><h3>Drop the link. Start the lore.</h3><div className="actions"><button className="btn" disabled={busy} onClick={share}>Share my book ↗</button><button className="btn secondary" onClick={copy}>Copy share link</button><button className="text-button" onClick={() => window.open(`https://wa.me/?text=${encodeURIComponent(`Answer my SlamBook on Slamy: ${url()}`)}`, '_blank', 'noopener,noreferrer')}>WhatsApp ↗</button></div><p className="small">For Instagram or Snapchat, copy the link and add it with your app’s link or story tools.</p><p role="status" className="share-notice">{notice}</p></section>;
}
