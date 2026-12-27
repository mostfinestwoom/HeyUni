import { emblem } from './art.js';
import { h, svg } from './dom.js';
import { growTree, TOTAL } from './tree.js';

export const MOTTO = 'Cada duda es energía';
const calm = matchMedia('(prefers-reduced-motion: reduce)');

/** Un guion tan largo como el trazo, desplazado hasta ocultarlo. Al volver a cero, la línea parece dibujarse sola. */
function draw(canvas, animate) {
  const { clientWidth: width, clientHeight: height } = canvas;
  canvas.setAttribute('viewBox', `0 0 ${width} ${height}`);
  const { strokes, nodes } = growTree(width, height);
  const play = (element, frames, start, duration) => animate &&
    element.animate(frames, { delay: start, duration, easing: 'ease-out', fill: 'backwards' });
  canvas.replaceChildren(
    // El resplandor es el mismo trazo, más ancho y translúcido: cuesta mucho menos que un desenfoque.
    ...strokes.flatMap(({ d, width, start, duration }) => [[4.5, 0.13, '#f59e0b'], [2.2, 0.28, '#f59e0b'], [1, 1, '#fef08a']].map(([scale, opacity, stroke]) => {
      const path = svg('path', { d, stroke, opacity, fill: 'none', 'stroke-width': width * scale, pathLength: 1, 'stroke-dasharray': 1 });
      play(path, [{ strokeDashoffset: 1 }, { strokeDashoffset: 0 }], start, duration);
      return path;
    })),
    ...nodes.flatMap(({ x, y, radius, start }) => [[2.8, 0.3, '#f59e0b'], [1, 1, '#fef08a']].map(([scale, opacity, fill]) => {
      const circle = svg('circle', { cx: x, cy: y, r: radius * scale, fill, opacity });
      play(circle, [{ r: '0' }, { r: `${radius * scale}px` }], start, 90);
      return circle;
    })));
}

/** Árbol a pantalla completa que se ajusta a la ventana. Deja de observar cuando se retira de la página. */
export function treeBackdrop() {
  const canvas = svg('svg', { class: 'tree', 'aria-hidden': 'true' });
  let growing = false, visible = false;
  new ResizeObserver(() => { if (visible && !growing) draw(canvas, false); }).observe(canvas);
  return {
    canvas,
    show() { visible = true; if (canvas.clientWidth) draw(canvas, false); },
    async grow() {
      visible = growing = true;
      draw(canvas, true);
      await new Promise(resolve => setTimeout(resolve, TOTAL + 90));
      growing = false;
    }
  };
}

/** Solo aparece una vez por pestaña, y nunca si la persona prefiere menos movimiento. */
export const introPending = () => !calm.matches && !sessionStorage.getItem('intro');

export function intro(tree, finished) {
  const prompt = h('span', { className: 'intro-prompt' }, 'Haz clic para iniciar');
  const screen = h('button', { type: 'button', className: 'intro', 'aria-label': 'HeyUni. Iniciar' },
    h('span', { className: 'intro-identity' }, emblem(92), h('span', {}, h('span', { className: 'intro-title' }, 'HeyUni'), h('span', { className: 'motto' }, MOTTO))), prompt);
  let step = 0;
  const leave = () => {
    if (step === 2) return;
    step = 2;
    sessionStorage.setItem('intro', '1');
    finished();
    screen.classList.add('leaving');
    setTimeout(() => screen.remove(), 450);
  };
  // Un clic hace crecer el árbol; otro salta la animación.
  screen.addEventListener('click', () => {
    if (step > 0) return leave();
    step = 1;
    prompt.classList.add('hidden');
    tree.grow().then(leave);
  });
  return screen;
}
