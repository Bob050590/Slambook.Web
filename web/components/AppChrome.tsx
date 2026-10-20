import Link from 'next/link';
import type { ReactNode } from 'react';

export function AppChrome({ children, wide = false }: { children: ReactNode; wide?: boolean }) {
  return <div className="app-shell"><a className="skip-link" href="#content">Skip to content</a>
    <header className="app-header"><Link href="/" className="brand" aria-label="SlamBook home">slam<i>book</i><sup aria-hidden="true">✳</sup></Link><nav aria-label="Main navigation"><Link href="/books">My books ↗</Link><Link href="/create" className="btn secondary compact">Make one</Link></nav></header>
    <main id="content" tabIndex={-1} className={wide ? 'page-wide' : ''}>{children}</main>
    <footer className="app-footer"><span>slambook ✳ for people aged 18+.</span><Link href="/account">Account</Link><Link href="/privacy">Privacy</Link><Link href="/terms">Terms</Link><Link href="/community">Community rules</Link><a href="mailto:bobby050590@gmail.com">Support</a></footer>
  </div>;
}

export function PageHeading({ eyebrow, title, children }: { eyebrow: string; title: string; children?: ReactNode }) {
  return <header className="page-heading"><span className="eyebrow">{eyebrow}</span><h1>{title}</h1>{children && <p>{children}</p>}</header>;
}
