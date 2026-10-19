import { themes, type Theme } from './design';

export async function storyPng({ creator, question, answer, theme }: { creator: string; question: string; answer: string; theme: Theme }): Promise<Blob> {
  const canvas = document.createElement('canvas'); canvas.width = 1080; canvas.height = 1920;
  const ctx = canvas.getContext('2d'); if (!ctx) throw new Error('Image downloads are unavailable in this browser.');
  ctx.fillStyle = themes.find(t => t.id === theme)?.color ?? '#FF4FA0'; ctx.fillRect(0, 0, 1080, 1920);
  ctx.fillStyle = '#24152F'; ctx.font = 'bold 60px Arial'; ctx.fillText('slambook ✳', 90, 160);
  function lines(text: string, font: string) {
    ctx!.font = font; const rows: string[] = [];
    for (const paragraph of text.split('\n')) {
      let line = '';
      for (const word of paragraph.split(/\s+/).filter(Boolean)) {
        const candidate = line ? `${line} ${word}` : word;
        if (line && ctx!.measureText(candidate).width > 880) { rows.push(line); line = ''; }
        if (ctx!.measureText(word).width > 880) {
          for (const char of Array.from(word)) { if (ctx!.measureText(line + char).width > 880) { rows.push(line); line = ''; } line += char; }
        } else line = line ? `${line} ${word}` : word;
      }
      rows.push(line);
    }
    return rows;
  }
  const texts = [`${creator}'s friendship lore`, question, `“${answer}”`];
  let size = 58; let blocks: { font: string; gap: number; rows: string[] }[] = [];
  do {
    blocks = texts.map((text, i) => { const px = Math.round(size * (i === 0 ? .6 : i === 1 ? .85 : 1)); const font = `${i ? 'bold ' : ''}${px}px Arial`; return { font, gap: Math.ceil(px * 1.3), rows: lines(text, font) }; });
    if (blocks.reduce((height, b) => height + b.rows.length * b.gap + 50, 0) <= 1320) break;
    size -= 2;
  } while (size >= 18);
  const contentHeight = blocks.reduce((height, b) => height + b.rows.length * b.gap + 50, 0);
  let y = 340 + Math.max(0, (1280 - contentHeight) / 2);
  for (const block of blocks) { ctx.font = block.font; for (const line of block.rows) { ctx.fillText(line, 90, y); y += block.gap; } y += 50; }
  ctx.font = '30px Arial'; ctx.fillText('Good friends. Great stories.', 90, 1790);
  return new Promise((resolve, reject) => canvas.toBlob(blob => blob ? resolve(blob) : reject(new Error('Could not create the image. Try again.')), 'image/png'));
}
