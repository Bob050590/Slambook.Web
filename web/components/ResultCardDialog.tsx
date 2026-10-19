'use client';
import { useId, useRef, useState } from 'react';
import type { Book, Reply } from '../lib/api';
import { storyPng } from '../lib/story-card';

export default function ResultCardDialog({ book, reply }: { book: Book; reply: Reply }) {
  const dialog = useRef<HTMLDialogElement>(null); const id = useId();
  const [questionId, setQuestionId] = useState(book.questions[0]?.id ?? '');
  const [excerpt, setExcerpt] = useState(''); const [approved, setApproved] = useState(false); const [busy, setBusy] = useState(false); const [notice, setNotice] = useState('');
  const question = book.questions.find(q => q.id === questionId);
  function open() { const first = book.questions[0]?.id ?? ''; setQuestionId(first); setExcerpt((reply.answers.find(a => a.questionId === first)?.value ?? '').slice(0, 280)); setApproved(false); setNotice(''); dialog.current?.showModal(); }
  async function download() {
    if (!approved || !question || !excerpt.trim()) return;
    setBusy(true); setNotice('');
    try {
      const blob = await storyPng({ creator: book.creatorDisplayName, question: question.text, answer: excerpt, theme: book.theme });
      const url = URL.createObjectURL(blob); const link = document.createElement('a'); link.href = url; link.download = 'slambook-story.png'; link.click(); setTimeout(() => URL.revokeObjectURL(url), 1000);
      setNotice('Story card downloaded. Upload it in Instagram, Snapchat, or WhatsApp.');
    } catch (e) { setNotice(e instanceof Error ? e.message : 'Could not download. Please try again.'); } finally { setBusy(false); }
  }
  return <><button className="btn secondary" onClick={open}>Make a story card ↗</button><dialog className="result-dialog" ref={dialog} aria-labelledby={`${id}-title`}>
    <button type="button" className="text-button dialog-close" onClick={() => dialog.current?.close()}>Close card preview ×</button><h2 id={`${id}-title`}>A little lore for your story.</h2><p>Sharing this answer makes it public. Your inbox stays private.</p>
    <div className="result-layout"><article className={`story-card theme-${book.theme}`} aria-label="Story card preview"><div className="story-brand">slambook ✳</div><p>{book.creatorDisplayName}&apos;s friendship lore</p><h3 data-long={(question?.text.length ?? 0) > 120}>{question?.text}</h3><blockquote>“{excerpt}”</blockquote><span className="pill">Good friends. Great stories.</span></article>
    <div><label htmlFor={`${id}-question`}>Choose an answer</label><select className="field" id={`${id}-question`} value={questionId} onChange={e => { setQuestionId(e.target.value); setExcerpt((reply.answers.find(a => a.questionId === e.target.value)?.value ?? '').slice(0, 280)); setApproved(false); setNotice(''); }}>{book.questions.map(q => <option key={q.id} value={q.id}>{q.text}</option>)}</select>
      <label htmlFor={`${id}-excerpt`}>Answer excerpt for your card</label><textarea className="field" id={`${id}-excerpt`} maxLength={280} rows={5} value={excerpt} onChange={e => { setExcerpt(e.target.value); setApproved(false); setNotice(''); }} aria-describedby={`${id}-help`} /><p className="small" id={`${id}-help`}>{excerpt.length}/280 characters. Long answers start with an excerpt. Editing this card does not change the saved response.</p>
      <p className="small">1080 × 1920 PNG. The respondent’s name is left out. Review the words for names or personal details before sharing.</p><label className="check-row"><input type="checkbox" checked={approved} onChange={e => setApproved(e.target.checked)} /> I reviewed this excerpt and want to make it public.</label><button className="btn" disabled={!approved || busy || !excerpt.trim()} onClick={download}>{busy ? 'Making your card…' : 'Download story card ↓'}</button><p role="status">{notice}</p>
    </div></div>
  </dialog></>;
}
