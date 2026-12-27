import { svg } from './dom.js';
import { decode, describe, layers } from './avatar.js';
import { JavaRandom, hashCode } from './random.js';

export const drawAvatar = (choice, size) => svg('svg', { viewBox: '0 0 200 200', width: size, height: size, class: 'avatar', role: 'img', 'aria-label': `Avatar. ${describe(choice)}` },
  layers(choice).map(([d, fill, stroke, width, mirrored]) =>
    svg('path', { d, fill, stroke, 'stroke-width': width, transform: mirrored ? 'translate(200 0) scale(-1 1)' : null })));

/** Junto a un nombre visible el retrato es decorativo: leerlo en voz alta solo repetiría. */
export function avatar(code, accountId, size) {
  const element = drawAvatar(decode(code, accountId), size);
  element.setAttribute('aria-hidden', 'true');
  return element;
}

/** Árbol de conocimiento dentro de un hexágono. */
export const emblem = size => svg('svg', { viewBox: '0 0 100 100', width: size, height: size, fill: 'none', 'aria-hidden': 'true' },
  svg('path', { d: 'M50,3 L91,26 L91,74 L50,97 L9,74 L9,26 Z', stroke: '#f59e0b', 'stroke-width': 3 }),
  svg('path', { d: 'M50,97 V24 M50,72 L30,56 V42 M50,72 L70,56 V42 M50,52 L38,34 M50,52 L62,34', stroke: '#fef08a', 'stroke-width': 2.6 }),
  [[30, 40], [38, 32], [50, 22], [62, 32], [70, 40]].map(([cx, cy]) => svg('circle', { cx, cy, r: 4, fill: '#fef08a' })));

const COVERS = ['#f59e0b', '#dc2626', '#8b5cf6', '#16a34a', '#38bdf8', '#ea580c'];

/** Portada de una materia, como las cápsulas de una biblioteca de juegos. El código de la materia es la semilla. */
export function capsule(code) {
  const random = new JavaRandom(hashCode(code)), color = COVERS[random.int(COVERS.length)];
  const cells = [];
  for (let row = 0; row < 5; row++) for (let column = 0; column < 9; column++) {
    const x = column * 56 + (row % 2) * 28, y = row * 49, lit = random.int(10);
    cells.push(svg('path', {
      d: `M${x},${y - 30} l26,15 v30 l-26,15 l-26,-15 v-30 Z`, stroke: color, 'stroke-width': 1.5,
      fill: lit < 3 ? color : 'none', 'fill-opacity': [0.55, 0.3, 0.15][lit] ?? 0, 'stroke-opacity': lit < 3 ? 0.9 : 0.22
    }));
  }
  return svg('svg', { viewBox: '0 0 460 196', class: 'capsule', 'aria-hidden': 'true', preserveAspectRatio: 'xMidYMid slice' },
    svg('rect', { width: 460, height: 196, fill: '#121212' }), cells,
    svg('text', { x: 24, y: 168, fill: '#fafafa', class: 'capsule-code' }, code));
}
