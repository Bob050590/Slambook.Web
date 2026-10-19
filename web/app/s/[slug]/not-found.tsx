import Link from 'next/link';
import { AppChrome, PageHeading } from '../../../components/AppChrome';
export default function MissingBook() {
  return <AppChrome><PageHeading eyebrow="This chapter is closed" title="Where did the lore go?">This SlamBook is unavailable. It may have been closed or the link may be incorrect.</PageHeading><Link className="btn" href="/create">Start your own SlamBook ↗</Link></AppChrome>;
}
