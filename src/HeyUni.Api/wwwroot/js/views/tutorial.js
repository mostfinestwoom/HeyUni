import { avatar } from '../art.js';
import { button, field, form, h, link } from '../dom.js';
import { LEVELS, tank } from './community.js';

const STEPS = [
  ['Vota la duda', 'Pulsa ▲ si una publicación te sirve. Los votos suben el nivel de quien la escribió.'],
  ['Responde', 'Envía la respuesta de ejemplo o escribe la tuya. Cada comentario suma 1 de energía.'],
  ['Publica tu duda', 'Cada publicación también suma 1. Con ella, esta comunidad cumple su cuota de hoy.']
];

/** Práctica local: usa los mismos elementos que una comunidad, pero no envía nada al servidor. */
export function tutorial(app) {
  localStorage.setItem('tutorial', '1');
  let step = 0;
  const said = h('p', { className: 'notice', role: 'status' }), energy = h('div', { className: 'stack' });
  const list = STEPS.map(([title, text], i) => h('li', {}, h('h2', {}, `${i + 1}. ${title}`), h('p', {}, text)));
  const score = h('span', { className: 'score' }, 2), level = h('span', { className: 'level' }, `Nivel ${LEVELS[0]}`);
  const up = button('▲', () => {
    score.textContent = 3;
    level.textContent = `Nivel ${LEVELS[1]}`;
    up.setAttribute('aria-pressed', 'true');
    next('Con tu voto suma 3 y sube al nivel II.', answer);
  });
  up.setAttribute('aria-label', 'Útil');
  const answer = h('textarea', { required: true, maxLength: 300, rows: 2, value: 'Prueba a dibujar los primeros pasos en papel.' });
  const replies = h('div', { className: 'comments' });
  const reply = form({
    fields: field('Tu respuesta', answer), submit: 'Comentar',
    action: () => {
      replies.append(h('article', { className: 'comment' }, h('p', { className: 'byline' }, avatar(app.me.avatar, app.me.accountId, 28), app.me.alias), h('p', { className: 'prose' }, answer.value)));
      reply.hidden = true;
      next('Tu respuesta llenó una celda del tanque.', publish);
    }
  });
  const publish = button('Publicar mi duda', () => next('Cuota cumplida. Ya sabes usar HeyUni.', done), 'primary');
  const done = link('Ver las comunidades', '#/comunidades', 'button primary');
  const skip = link('Saltar el tutorial', '#/comunidades', 'button');

  function paint() {
    list.forEach((item, i) => {
      item.className = i < step ? 'done' : '';
      if (i === step) item.setAttribute('aria-current', 'step'); else item.removeAttribute('aria-current');
    });
    const produced = Math.max(3, 2 + step);
    energy.replaceChildren(tank(produced, 5), h('p', {}, h('strong', { className: 'figure' }, `${produced} / 5`)));
    up.disabled = step !== 0;
    reply.querySelectorAll('textarea, button').forEach(control => { control.disabled = step !== 1; });
    publish.disabled = step !== 2;
    publish.hidden = step === 3;
    done.hidden = step !== 3;
    skip.hidden = step === 3;
  }
  function next(message, focus) {
    step++;
    said.textContent = message;
    paint();
    focus.focus();
  }
  paint();

  return [
    h('div', { className: 'heading' }, h('div', {}, h('h1', {}, 'Tutorial'),
      h('p', {}, 'En HeyUni estudiantes de distintas universidades resuelven dudas en comunidades. Practica aquí: nada de esto se publica.')), skip),
    h('ol', { className: 'steps' }, list),
    said,
    h('div', { className: 'columns' },
      h('div', {},
        h('article', { className: 'post' },
          h('div', { className: 'votes', role: 'group', 'aria-label': 'Utilidad' }, up, score),
          h('div', { className: 'post-content' }, h('h2', {}, '¿Cómo sé cuándo termina una función recursiva?'),
            h('p', { className: 'byline' }, avatar('6-0-1-3-1-0', '', 32), 'Búho Nocturno 27', level),
            h('p', { className: 'prose' }, 'Mi programa se queda repitiendo lo mismo y no entiendo dónde debería parar.'), replies, reply)),
        h('div', { className: 'row' }, publish, done)),
      h('aside', { 'aria-label': 'Energía de ejemplo' }, h('h2', {}, 'Energía de hoy'), energy,
        h('p', { className: 'muted' }, 'La cuota es de un aporte por integrante, con un mínimo de 5.'))),
    h('section', {}, h('h2', {}, 'Qué hay en cada sección'), h('dl', { className: 'guide' },
      h('dt', {}, 'Comunidades'), h('dd', {}, 'Únete a una abierta, entra con un enlace de invitación o crea la tuya.'),
      app.me.university && [h('dt', {}, 'Biblioteca'), h('dd', {}, 'Tus materias y las actividades que completaste.'),
        h('dt', {}, 'Tienda'), h('dd', {}, 'Canjea los puntos de tus logros.')],
      h('dt', {}, 'Tu perfil'), h('dd', {}, 'Está arriba a la derecha. Ahí cambias tu alias, tu avatar y tu contraseña.')))
  ];
}
