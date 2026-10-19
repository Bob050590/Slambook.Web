export type Question = { id: string; text: string };
export type Template = { id: string; emoji: string; title: string; description: string; questions: string[] };
export type DemoResponse = { id: string; name: string; answers: string[]; time: string };

export const templates: Template[] = [
  { id: 'besties', emoji: '✿', title: 'Bestie energy', description: 'The lore. The laughs. The inside jokes.', questions: ['What was your first impression of me?', 'What is our most iconic memory?', 'Describe my energy in three words.'] },
  { id: 'real', emoji: '↗', title: 'Keep it real', description: 'A little honest. A little unexpected.', questions: ['What is something you admire about me?', 'What song reminds you of me?', 'What should we do together someday?'] },
  { id: 'chaos', emoji: '★', title: 'Pure chaos', description: 'For the group chat with no filter.', questions: ['What would my reality show be called?', 'What is my most predictable move?', 'What fictional character is my twin?'] },
];

export const sampleResponses: DemoResponse[] = [
  { id: 'sample-1', name: 'Anonymous', time: 'Sample · 2 min ago', answers: ['Quiet at first. Main character by lunch.', 'Getting lost on the way to a place we go every week.', 'Sunshine, chaos, loyalty.'] },
  { id: 'sample-2', name: 'Jules', time: 'Sample · 12 min ago', answers: ['You had the best playlist in the room.', 'Our late-night snack mission.', 'Warm, funny, unstoppable.'] },
];
