import './globals.css';
export const metadata = { title: 'SlamBook — Your friends, your stories', description: 'Make a SlamBook and see what your friends have to say.' };
export default function RootLayout({children}:{children:React.ReactNode}) {return <html lang="en"><body>{children}</body></html>}
