import type { ButtonHTMLAttributes, InputHTMLAttributes, ReactNode } from 'react';

export function Button({ children, tone = 'primary', className = '', ...props }: ButtonHTMLAttributes<HTMLButtonElement> & { tone?: 'primary' | 'secondary' | 'quiet'; children: ReactNode }) {
  return <button className={`ux-button ux-button--${tone} ${className}`} {...props}>{children}</button>;
}

export function Panel({ children, className = '' }: { children: ReactNode; className?: string }) {
  return <div className={`ux-panel ${className}`}>{children}</div>;
}

export function Field({ label, id, hint, ...props }: InputHTMLAttributes<HTMLInputElement> & { label: string; id: string; hint?: string }) {
  return <div className="ux-field"><label htmlFor={id}>{label}</label><input id={id} aria-describedby={hint ? `${id}-hint` : undefined} {...props} />{hint && <small id={`${id}-hint`}>{hint}</small>}</div>;
}

export function Heading({ eyebrow, title, children }: { eyebrow: string; title: string; children?: ReactNode }) {
  return <header className="ux-heading"><span className="ux-eyebrow">{eyebrow}</span><h1 tabIndex={-1} id="prototype-heading">{title}</h1>{children && <p>{children}</p>}</header>;
}

export function ResultCard({ question, answer, creator }: { question: string; answer: string; creator: string }) {
  return <article className="ux-result"><div className="ux-result-brand">slambook ✳</div><p>{creator}&apos;s friendship lore</p><h2>{question}</h2><blockquote>“{answer}”</blockquote><span className="ux-pill">Good friends. Great stories.</span></article>;
}
