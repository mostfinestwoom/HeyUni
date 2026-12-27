import { JavaRandom } from './random.js';

/** Duración en ms del tronco y de cada nivel de ramas: 600 + 4 x 270 = 1,68 s. */
export const TRUNK = 600, LEVEL = 270, LEVELS = 4, TOTAL = TRUNK + LEVEL * LEVELS;

/**
 * Calcula el árbol sin dibujarlo. La semilla fija hace que sea siempre el mismo.
 * El tronco pasa bajo el título, sube en diagonal y se abre en ramas en la mitad superior derecha.
 */
export function growTree(width, height) {
  const random = new JavaRandom(7), strokes = [], nodes = [];
  const point = (...values) => values.map(value => value.toFixed(1)).join(' ');
  const x = width * 0.60, y = height * 0.50, reach = Math.hypot(width, height) * 0.125;
  strokes.push({ d: `M${point(0, height - 30)} C${point(width * 0.46, height - 30, width * 0.52, height * 0.80, x, y)}`, width: 4.5, start: 0, duration: TRUNK });

  function branch(x, y, angle, length, level, start) {
    const radians = angle * Math.PI / 180, bend = (angle + (random.double() - 0.5) * 34) * Math.PI / 180;
    const endX = x + Math.cos(radians) * length, endY = y + Math.sin(radians) * length;
    // Los niveles acaban a tiempo aunque sus ramas salgan escalonadas.
    const duration = LEVEL - 25 * (LEVELS - 1) / LEVELS;
    strokes.push({ d: `M${point(x, y)} Q${point(x + Math.cos(bend) * length * 0.55, y + Math.sin(bend) * length * 0.55, endX, endY)}`, width: 3.4 / level, start, duration });
    if (level === LEVELS || (level > 1 && random.int(5) === 0)) {
      nodes.push({ x: endX, y: endY, radius: level === LEVELS ? 2.6 : 3.8, start: start + duration });
      return;
    }
    for (const side of [-1, 1])
      branch(endX, endY, angle + side * (14 + random.int(20)), length * (0.62 + random.double() * 0.18), level + 1, start + duration);
  }
  [-78, -52, -27, -4].forEach((angle, i) => branch(x, y, angle, reach, 1, TRUNK + i * 25));
  return { strokes, nodes };
}
