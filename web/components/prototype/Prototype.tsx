'use client';

import Link from 'next/link';
import { useEffect, useRef, useState } from 'react';
import { templates, sampleResponses, type DemoResponse, type Question } from '../../lib/prototype-data';
import { Button, Field, Heading, Panel, ResultCard } from './ui';

type Screen = 'landing' | 'onboarding' | 'templates' | 'editor' | 'public' | 'success' | 'dashboard' | 'cards';
type PreviewState = 'ready' | 'loading' | 'empty' | 'error';
const screens: { id: Screen; label: string }[] = [
  { id: 'landing', label: 'Home' }, { id: 'onboarding', label: 'Setup' }, { id: 'templates', label: 'Templates' },
  { id: 'editor', label: 'Editor' }, { id: 'public', label: 'Answer' }, { id: 'success', label: 'Success' },
  { id: 'dashboard', label: 'Dashboard' }, { id: 'cards', label: 'Result card' },
];

export default function Prototype() {
  const [screen, setScreen] = useState<Screen>('landing');
  const [preview, setPreview] = useState<PreviewState>('ready');
  const [creator, setCreator] = useState('Alex');
  const [title, setTitle] = useState('The Alex lore');
  const [templateId, setTemplateId] = useState('besties');
  const [questions, setQuestions] = useState<Question[]>(templates[0].questions.map((text, i) => ({ id: `q-${i}`, text })));
  const [answers, setAnswers] = useState<Record<string, string>>({});
  const [anonymous, setAnonymous] = useState(true);
  const [respondent, setRespondent] = useState('');
  const [responses, setResponses] = useState<DemoResponse[]>(sampleResponses);
  const [selectedResponse, setSelectedResponse] = useState('sample-1');
  const [cardIndex, setCardIndex] = useState(0);
  const [notice, setNotice] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [approved, setApproved] = useState(false);
  const nextId = useRef(3);
  const timer = useRef<ReturnType<typeof setTimeout> | null>(null);
  const firstRender = useRef(true);

  useEffect(() => () => { if (timer.current) clearTimeout(timer.current); }, []);
  useEffect(() => {
    if (firstRender.current) { firstRender.current = false; return; }
    document.getElementById('prototype-heading')?.focus();
  }, [screen]);

  function go(next: Screen) {
    if (timer.current) clearTimeout(timer.current);
    setBusy(false); setScreen(next); setPreview('ready'); setError(''); setNotice(''); setApproved(false);
  }
  function chooseTemplate(id: string) {
    const template = templates.find(t => t.id === id)!;
    setTemplateId(id);
    setQuestions(template.questions.map(text => ({ id: `q-${nextId.current++}`, text })));
    setAnswers({}); setResponses([]); go('editor');
  }
  function changeQuestions(next: Question[]) {
    setQuestions(next); setResponses([]); setAnswers({});
  }
  function moveQuestion(index: number, offset: number) {
    const next = [...questions];
    [next[index], next[index + offset]] = [next[index + offset], next[index]];
    changeQuestions(next);
  }
  function sendAnswers() {
    if (questions.some(q => !answers[q.id]?.trim()) || (!anonymous && !respondent.trim())) {
      setError('Add an answer to every question and a name if you chose named answers.'); return;
    }
    setBusy(true); setError('');
    timer.current = setTimeout(() => {
      const response = { id: `response-${Date.now()}`, name: anonymous ? 'Anonymous' : respondent.trim(), answers: questions.map(q => answers[q.id].trim()), time: 'Just now · demo' };
      setResponses(current => [response, ...current]); setSelectedResponse(response.id); setCardIndex(0); go('success');
    }, 650);
  }
  async function copyLink() {
    try {
      await navigator.clipboard.writeText(`${location.origin}/prototype#answer`);
      setNotice('Demo link copied. It opens a fresh sample; your edits stay in this tab.');
    } catch { setNotice('Copy this demo address manually: ' + location.origin + '/prototype#answer'); }
  }
  useEffect(() => {
    function readHash() { if (location.hash === '#answer') { setScreen('public'); setPreview('ready'); } }
    readHash(); window.addEventListener('hashchange', readHash);
    return () => window.removeEventListener('hashchange', readHash);
  }, []);

  async function downloadCard() {
    const response = responses.find(r => r.id === selectedResponse) ?? responses[0];
    if (!response || !approved) return;
    // Export only the reviewed answer; never include respondent identity.
    const canvas = document.createElement('canvas'); canvas.width = 1080; canvas.height = 1920;
    const ctx = canvas.getContext('2d'); if (!ctx) { setNotice('Image export is unavailable in this browser.'); return; }
    ctx.fillStyle = '#A78BFA'; ctx.fillRect(0, 0, 1080, 1920);
    ctx.fillStyle = '#24152F'; ctx.font = 'bold 58px Arial'; ctx.fillText('slambook ✳', 90, 160);
    function lines(text: string, font: string) {
      ctx!.font = font;
      const result: string[] = []; let line = '';
      for (const char of Array.from(text)) {
        if ((ctx!.measureText(line + char).width > 880 || char === '\n') && line) { result.push(line); line = ''; }
        if (char !== '\n') line += char;
      }
      if (line) result.push(line);
      return result;
    }
    let size = 54;
    const texts = [`${creator}'s friendship lore`, questions[cardIndex]?.text ?? '', `“${response.answers[cardIndex] ?? ''}”`];
    let blocks: { font: string; gap: number; content: string[] }[] = [];
    // Fit long names/prompts and unbroken text into the story safe area.
    do {
      blocks = texts.map((text, i) => {
        const fontSize = i === 0 ? Math.round(size * .65) : i === 1 ? Math.round(size * .88) : size;
        const font = `${i === 0 ? '' : 'bold '}${fontSize}px Arial`;
        return { font, gap: Math.ceil(fontSize * 1.3), content: lines(text, font) };
      });
      if (blocks.reduce((height, b) => height + b.content.length * b.gap + 50, 0) <= 1320) break;
      size -= 2;
    } while (size >= 18);
    let y = 340;
    for (const block of blocks) {
      ctx.font = block.font;
      for (const line of block.content) { ctx.fillText(line, 90, y); y += block.gap; }
      y += 50;
    }
    ctx.font = '30px Arial'; ctx.fillText('Good friends. Great stories.', 90, 1790);
    const link = document.createElement('a'); link.download = 'slambook-story.png'; link.href = canvas.toDataURL('image/png'); link.click();
    setNotice('Story card downloaded. Add it to your story in your social app.');
  }

  const currentResponse = responses.find(r => r.id === selectedResponse) ?? responses[0];
  const validBook = creator.trim() && title.trim() && questions.length > 0 && questions.every(q => q.text.trim());
  const answersComplete = questions.every(q => answers[q.id]?.trim()) && (anonymous || respondent.trim());

  return <div className="ux-root">
    <a className="ux-skip" href="#ux-content">Skip to content</a>
    <div className="ux-demo-banner">INTERACTIVE DESIGN PROTOTYPE <span>Mock data · resets on refresh · no sign-in</span></div>
    <div className="ux-shell">
      <header className="ux-topbar"><button className="ux-logo" onClick={() => go('landing')} aria-label="SlamBook home">slam<span>book</span><sup>✳</sup></button><Button tone="quiet" onClick={() => go('dashboard')}>My demo book ↗</Button></header>
      <nav className="ux-screen-nav" aria-label="Prototype screens">{screens.map(s => <button key={s.id} aria-current={screen === s.id ? 'page' : undefined} onClick={() => go(s.id)}>{s.label}</button>)}</nav>
      <main id="ux-content" className={`ux-content ux-screen-${screen}`}>
        {screen === 'landing' ? <>
          <div className="ux-hero"><div><Heading eyebrow="Less scrolling. More lore." title="Your friends. Your lore. Your SlamBook.">The friendship book, reimagined for your group chat. Ask the good questions. Get the unexpected answers.</Heading><div className="ux-actions"><Button onClick={() => go('onboarding')}>Make my SlamBook ↗</Button><Button tone="secondary" onClick={() => go('public')}>Try answering one</Button></div><p className="ux-caption">Made for sharing. No account needed to answer.</p></div><div className="ux-cover" aria-label="Example SlamBook cover"><span className="ux-sticker">FOR THE GROUP CHAT</span><span className="ux-cover-star" aria-hidden="true">✳</span><p>the friendship files</p><h2>Tell me<br />the lore.</h2><span className="ux-pill">3 questions. All you.</span><div className="ux-cover-footer">ALEX&apos;S SLAMBOOK <span>↗</span></div></div></div>
          <section className="ux-how" aria-label="How it works">{[['01', 'Make it yours', 'Pick a vibe. Ask what you really want to know.'], ['02', 'Drop the link', 'Group chat, story, or your favorite person.'], ['03', 'Meet your lore', 'Read the sweet, funny, totally unexpected replies.']].map(([n, heading, text]) => <Panel key={n}><span className="ux-step-number">{n}</span><h2>{heading}</h2><p>{text}</p></Panel>)}</section>
          <p className="ux-caption">Want the original working flow? <Link href="/create">Create a prototype book</Link>.</p>
        </> : <>
          {screen === 'onboarding' && <><Heading eyebrow="01 / Make it yours" title="First, the main character.">What should your friends call you?</Heading><Panel><form onSubmit={e => { e.preventDefault(); go('templates'); }}><Field id="creator" label="Your name" value={creator} maxLength={60} required onChange={e => setCreator(e.target.value)} autoComplete="given-name" /><Field id="book-title" label="Your book title" value={title} maxLength={120} required onChange={e => setTitle(e.target.value)} hint="Try ‘The Alex lore’ or ‘Be honest with me’." /><p className="ux-caption">Demo setup only. Account creation and private access come in a later production phase.</p><Button type="submit" disabled={!creator.trim() || !title.trim()}>Pick my vibe →</Button></form></Panel></>}
          {screen === 'templates' && <><Heading eyebrow="02 / Pick a vibe" title="What’s your energy?">Start with a template. Every question is yours to change. Selecting a template replaces the demo draft.</Heading><div className="ux-template-grid">{templates.map(t => <button key={t.id} className={`ux-template ux-template-${t.id}`} onClick={() => chooseTemplate(t.id)}><span className="ux-template-icon" aria-hidden="true">{t.emoji}</span><h2>{t.title}</h2><p>{t.description}</p><span className="ux-template-foot">3 questions <span>Use template ↗</span></span></button>)}</div><Button tone="quiet" onClick={() => go('onboarding')}>← Back to setup</Button></>}
          {screen === 'editor' && <><Heading eyebrow="03 / The good questions" title="Make them do a little thinking.">Edit, add, or reorder. Keep it fun, keep it kind. Editing clears sample replies.</Heading><Panel><form onSubmit={e => { e.preventDefault(); setAnswers({}); go('public'); }}><Field id="editor-title" label="Book title" value={title} maxLength={120} required onChange={e => setTitle(e.target.value)} /><div className="ux-question-list">{questions.map((q, i) => <div className="ux-question" key={q.id}><Field id={q.id} label={`Question ${i + 1}`} value={q.text} maxLength={250} required onChange={e => changeQuestions(questions.map(item => item.id === q.id ? { ...item, text: e.target.value } : item))} /><div className="ux-inline"><Button tone="quiet" type="button" aria-label={`Move question ${i + 1} up`} disabled={i === 0} onClick={() => moveQuestion(i, -1)}>↑</Button><Button tone="quiet" type="button" aria-label={`Move question ${i + 1} down`} disabled={i === questions.length - 1} onClick={() => moveQuestion(i, 1)}>↓</Button><Button tone="quiet" type="button" disabled={questions.length === 1} onClick={() => changeQuestions(questions.filter(item => item.id !== q.id))} aria-label={`Remove question ${i + 1}`}>Remove</Button></div></div>)}</div><div className="ux-actions"><Button tone="secondary" type="button" disabled={questions.length >= 12} onClick={() => changeQuestions([...questions, { id: `q-${nextId.current++}`, text: '' }])}>+ Add question ({questions.length}/12)</Button><Button type="submit" disabled={!validBook}>Preview my book ↗</Button></div></form></Panel><Button tone="quiet" onClick={() => go('templates')}>← Templates</Button></>}
          {screen === 'public' && <><Heading eyebrow={`${creator || 'Alex'}’s SlamBook · ${templateId === 'chaos' ? 'Pure chaos' : 'Friendship files'}`} title={title || 'The friendship lore'}>A little honest. A little iconic. Your answers make the story.</Heading><div className="ux-two-column"><Panel><form onSubmit={e => { e.preventDefault(); sendAnswers(); }}><fieldset disabled={busy}><legend>How do you want to answer?</legend><div className="ux-identity"><label><input type="radio" name="identity" checked={anonymous} onChange={() => setAnonymous(true)} /> Anonymous</label><label><input type="radio" name="identity" checked={!anonymous} onChange={() => setAnonymous(false)} /> With my name</label></div>{!anonymous && <Field id="respondent" label="Your display name" maxLength={60} required value={respondent} onChange={e => setRespondent(e.target.value)} />}<p className="ux-caption">{anonymous ? 'No name will be included with these demo answers.' : 'This is a self-reported name, not a verified identity.'}</p>{questions.map((q, i) => <div className="ux-field" key={q.id}><label htmlFor={`answer-${q.id}`}><span className="ux-question-number">{String(i + 1).padStart(2, '0')}</span>{q.text || 'Your question'}</label><textarea id={`answer-${q.id}`} rows={3} maxLength={280} required value={answers[q.id] ?? ''} onChange={e => setAnswers(a => ({ ...a, [q.id]: e.target.value }))} placeholder="Tell the story…" aria-describedby={`count-${q.id}`} /><small id={`count-${q.id}`}>{(answers[q.id] ?? '').length}/280 · Required</small></div>)}{error && <p className="ux-error" role="alert">{error}</p>}<Button type="submit" disabled={busy || !answersComplete}>{busy ? 'Sending your good energy…' : 'Send my answers ↗'}</Button></fieldset></form></Panel><aside className="ux-aside"><span aria-hidden="true">✳</span><h2>Be real.<br />Be kind.<br />Be you.</h2><p>This demo keeps answers only in this tab. Nothing is sent to a server.</p></aside></div></>}
          {screen === 'success' && <><Heading eyebrow="Good energy delivered" title="You’re officially part of the lore.">Thanks for making someone’s day. Now it’s your friends’ turn.</Heading><Panel className="ux-success"><span className="ux-success-mark" aria-hidden="true">✳</span><h2>Okay, but what would they say about you?</h2><p>Keep this question style, make it yours, and start your own friendship files.</p><Button onClick={() => { setCreator(''); setTitle('My friendship files'); setAnswers({}); setResponses([]); go('onboarding'); }}>Make my own SlamBook ↗</Button><Button tone="quiet" onClick={() => go('dashboard')}>Inspect demo responses</Button></Panel><p className="ux-caption">Submitted answers are local mock data. The demo dashboard has no authentication.</p></>}
          {(screen === 'dashboard' || screen === 'cards') && <><Heading eyebrow="Creator space · simulated access" title={screen === 'dashboard' ? 'Your friendship files.' : 'A little lore for your story.'}>{screen === 'dashboard' ? 'A preview of your future private inbox. Every response here is sample data or a submission from this tab.' : 'Choose one answer, review it, then download a story card. Sharing an answer makes it public.'}</Heading><div className="ux-state-tools"><label htmlFor="preview-state">Preview state</label><select id="preview-state" value={preview} onChange={e => setPreview(e.target.value as PreviewState)}><option value="ready">Ready</option><option value="loading">Loading</option><option value="empty">Empty</option><option value="error">Error</option></select></div>
            {preview === 'loading' ? <Panel><div role="status" aria-live="polite"><p>Loading demo responses…</p><div className="ux-skeleton" /><div className="ux-skeleton" /></div><Button tone="secondary" onClick={() => setPreview('ready')}>Finish loading preview</Button></Panel> : preview === 'error' ? <Panel><p className="ux-error" role="alert">We couldn’t load your responses. Your book is still here.</p><Button onClick={() => setPreview('ready')}>Try again</Button></Panel> : preview === 'empty' || !currentResponse ? <Panel><h2>The lore starts with one friend.</h2><p>No replies yet. Try answering your demo book to see one here.</p><Button onClick={() => go('public')}>Answer demo book ↗</Button></Panel> : screen === 'dashboard' ? <><div className="ux-dashboard-summary"><Panel><span className="ux-eyebrow">YOUR BOOK</span><h2>{title}</h2><p>{responses.length} demo responses · {questions.length} questions</p><div className="ux-actions"><Button onClick={copyLink}>Copy demo link ↗</Button><Button tone="secondary" onClick={() => go('public')}>Preview book</Button></div></Panel><Panel className="ux-lime-panel"><span className="ux-big-number">{responses.length.toString().padStart(2, '0')}</span><p>little pieces of your lore</p></Panel></div><div className="ux-two-column"><Panel><h2>The replies</h2><div className="ux-response-list">{responses.map(r => <button key={r.id} aria-pressed={currentResponse.id === r.id} onClick={() => { setSelectedResponse(r.id); setCardIndex(0); }}><span className="ux-avatar" aria-hidden="true">{r.name === 'Anonymous' ? '?' : r.name[0]}</span><span><strong>{r.name}</strong><small>{r.time}</small></span><span aria-hidden="true">↗</span></button>)}</div></Panel><Panel><h2>{currentResponse.name}&apos;s answers</h2>{questions.map((q, i) => <div className="ux-answer-detail" key={q.id}><h3>{q.text}</h3><p>{currentResponse.answers[i]}</p></div>)}<Button tone="secondary" onClick={() => { setCardIndex(0); go('cards'); }}>Design a story card ↗</Button></Panel></div></> : <div className="ux-two-column"><ResultCard creator={creator || 'Alex'} question={questions[cardIndex]?.text ?? ''} answer={currentResponse.answers[cardIndex] ?? ''} /><Panel><h2>Give this moment a little spotlight.</h2><div className="ux-field"><label htmlFor="card-answer">Choose an answer</label><select id="card-answer" value={cardIndex} onChange={e => { setCardIndex(Number(e.target.value)); setApproved(false); }}>{questions.map((q, i) => <option value={i} key={q.id}>{q.text}</option>)}</select></div><p>1080 × 1920 PNG · story format. The exported card leaves out the respondent’s name. Check the answer for names or personal details before sharing.</p><label className="ux-check"><input type="checkbox" checked={approved} onChange={e => setApproved(e.target.checked)} /> I reviewed this answer and want to make it public.</label><div className="ux-stack"><Button disabled={!approved} onClick={downloadCard}>Download story card ↓</Button><Button tone="secondary" onClick={copyLink}>Copy demo book link ↗</Button><Button tone="quiet" onClick={() => go('dashboard')}>← Back to replies</Button></div><p className="ux-caption">Upload the PNG in Instagram, Snapchat, or WhatsApp yourself. This demo does not post to social accounts.</p></Panel></div>}
          </>}
        </>}
        <div className="ux-notice" role="status" aria-live="polite">{notice}</div>
      </main>
      <footer className="ux-footer"><span>slambook ✳ made for your people.</span><Link href="/">Original prototype</Link><button onClick={() => { setResponses(sampleResponses); setQuestions(templates[0].questions.map((text, i) => ({ id: `reset-${i}`, text }))); setCreator('Alex'); setTitle('The Alex lore'); setTemplateId('besties'); setAnswers({}); setRespondent(''); setAnonymous(true); setSelectedResponse('sample-1'); setCardIndex(0); go('landing'); }}>Reset demo</button></footer>
    </div>
  </div>;
}
