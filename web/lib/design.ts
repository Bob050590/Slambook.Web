export const themes = [
  { id: 'pink', name: 'Hot pink', color: '#FF4FA0' },
  { id: 'lavender', name: 'Lavender', color: '#A78BFA' },
  { id: 'lime', name: 'Electric lime', color: '#C8FF52' },
] as const;
export type Theme = typeof themes[number]['id'];
export const templates = [
  { id: 'besties', emoji: '✿', title: 'Bestie energy', description: 'The lore. The laughs. The inside jokes.', theme: 'pink' as Theme, questions: ['What was your first impression of me?', 'What is our most iconic memory?', 'Describe my energy in three words.'] },
  { id: 'real', emoji: '↗', title: 'Keep it real', description: 'A little honest. A little unexpected.', theme: 'lavender' as Theme, questions: ['What is something you admire about me?', 'What song reminds you of me?', 'What should we do together someday?'] },
  { id: 'chaos', emoji: '★', title: 'Pure chaos', description: 'For the group chat with no filter.', theme: 'lime' as Theme, questions: ['What would my reality show be called?', 'What is my most predictable move?', 'What fictional character is my twin?'] },
];
