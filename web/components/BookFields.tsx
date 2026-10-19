'use client';
import { themes, type Theme } from '../lib/design';
import { useState } from 'react';
export type BookDraft = { creatorDisplayName: string; title: string; questions: string[]; theme?: Theme };
export const defaults = ['What was your first impression of me?', 'Describe me in three words.', 'What is your favorite memory with me?', 'What is one thing I always do?', 'What should we do together someday?'];
export function validDraft(draft: BookDraft) { return draft.creatorDisplayName.trim() && draft.title.trim() && draft.questions.length > 0 && draft.questions.every(q => q.trim()); }
export default function BookFields({ value, onChange, prefix = 'book' }: { value: BookDraft; onChange: (value: BookDraft) => void; prefix?: string }) {
  const [notice, setNotice] = useState('');
  function move(index: number, offset: number) {
    const questions = [...value.questions];
    [questions[index], questions[index + offset]] = [questions[index + offset], questions[index]];
    onChange({ ...value, questions }); setNotice(`Question ${index + 1} moved to position ${index + offset + 1}.`);
    requestAnimationFrame(() => document.getElementById(`${prefix}-q-${index + offset}`)?.focus());
  }
  return <>
    <fieldset><legend>Choose your color</legend><div className="theme-options">{themes.map(theme => <button key={theme.id} type="button" className={`theme-option theme-${theme.id}`} aria-pressed={(value.theme ?? 'pink') === theme.id} onClick={() => onChange({ ...value, theme: theme.id })}>{(value.theme ?? 'pink') === theme.id ? '✓ ' : ''}{theme.name}</button>)}</div></fieldset>
    <label htmlFor={`${prefix}-name`}>Your name</label><input id={`${prefix}-name`} className="field" maxLength={60} required value={value.creatorDisplayName} onChange={e => onChange({ ...value, creatorDisplayName: e.target.value })} />
    <label htmlFor={`${prefix}-title`}>Book title</label><input id={`${prefix}-title`} className="field" maxLength={120} required value={value.title} onChange={e => onChange({ ...value, title: e.target.value })} />
    {value.questions.map((q, i) => <div key={i} className="question-row"><label htmlFor={`${prefix}-q-${i}`}>Question {i + 1}</label><input id={`${prefix}-q-${i}`} className="field" maxLength={250} required value={q} onChange={e => onChange({ ...value, questions: value.questions.map((text, index) => index === i ? e.target.value : text) })} />
      <div className="question-tools"><button type="button" className="text-button" disabled={i === 0} aria-label={`Move question ${i + 1} up`} onClick={() => move(i, -1)}>↑ Move up</button><button type="button" className="text-button" disabled={i === value.questions.length - 1} aria-label={`Move question ${i + 1} down`} onClick={() => move(i, 1)}>↓ Move down</button><button type="button" className="text-button" disabled={value.questions.length <= 1} onClick={() => onChange({ ...value, questions: value.questions.filter((_, index) => index !== i) })}>Remove question {i + 1}</button></div></div>)}
    <p className="small" role="status">{notice}</p>
    <button className="btn secondary" type="button" disabled={value.questions.length >= 12} onClick={() => onChange({ ...value, questions: [...value.questions, ''] })}>+ Add question ({value.questions.length}/12)</button>
  </>;
}
