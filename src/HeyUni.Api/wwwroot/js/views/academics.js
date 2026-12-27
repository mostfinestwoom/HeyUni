import { get, post } from '../api.js';
import { capsule } from '../art.js';
import { button, confirm, h, time, toast } from '../dom.js';

const percent = subject => subject.progressPercent == null ? 'Sin requisitos' : `${Number(subject.progressPercent)} %`;
const points = value => value === 1 ? '1 punto' : `${value} puntos`;

export async function library(app, selected) {
  const [subjects, merits] = await Promise.all([get('/me/library'), get('/me/merits')]);
  if (!subjects.length) return [h('h1', {}, 'Biblioteca'), h('p', { className: 'empty' }, 'Todavía no tienes materias matriculadas.')];
  const detail = await get(`/me/library/${selected ?? subjects[0].offeringId}`), subject = detail.subject;
  const own = merits.filter(merit => merit.subjectName === subject.name);
  return [h('h1', {}, 'Biblioteca'), h('div', { className: 'library' },
    h('nav', { 'aria-label': 'Mis materias' }, subjects.map(item => h('a', { href: `#/biblioteca/${item.offeringId}`, 'aria-current': item.offeringId === subject.offeringId ? 'page' : null },
      h('span', {}, item.name), h('span', { className: 'muted' }, percent(item))))),
    h('div', {}, h('div', { className: 'hero' }, capsule(subject.code), h('div', { className: 'hero-text' }, h('h2', {}, subject.name), h('p', {}, `Período ${subject.termCode}, sección ${subject.sectionCode}`))),
      subject.progressPercent == null ? h('p', {}, 'Esta materia no tiene actividades obligatorias, así que no se calcula un avance.')
        : h('div', { className: 'progress' }, h('strong', { className: 'figure' }, percent(subject)),
          h('progress', { max: 100, value: Number(subject.progressPercent), 'aria-label': 'Avance' }), h('span', { className: 'muted' }, `${subject.completedCount} de ${subject.requiredCount} actividades obligatorias`)),
      h('h3', {}, 'Actividades'),
      h('ul', { className: 'checklist' }, detail.activities.map(item => h('li', { className: item.completed ? 'done' : '' }, h('span', {}, item.name), h('span', { className: 'muted' }, item.completed ? 'Completada' : item.required ? 'Pendiente' : 'Opcional')))),
      h('h3', {}, 'Logros'),
      own.length ? h('ul', { className: 'merits' }, own.map(merit => h('li', {}, h('strong', {}, merit.title), h('span', { className: 'notice' }, points(merit.points)), h('span', { className: 'muted' }, time(merit.awardedAt)))))
        : h('p', { className: 'empty' }, 'Aún no hay logros en esta materia. Llegan al avanzar en las actividades obligatorias.')))];
}

export async function store(app) {
  const data = await get('/me/store');
  return [
    h('div', { className: 'heading' }, h('h1', {}, 'Tienda'), h('p', { className: 'balance' }, h('strong', { className: 'figure' }, data.balance), ' puntos disponibles')),
    h('p', { className: 'muted' }, 'Los puntos se ganan con los logros de tus materias.'),
    h('div', { className: 'cards' }, data.items.map(item => {
      // Una clave por artículo en pantalla: si se pierde la respuesta, repetir el canje no vuelve a cobrar.
      const idempotencyKey = crypto.randomUUID(), missing = item.pointsPrice - data.balance;
      const redeem = button(item.stock === 0 ? 'Agotado' : missing > 0 ? `Te faltan ${missing}` : 'Canjear', () => confirm('Confirmar canje',
        `${item.name} por ${points(item.pointsPrice)}. Te quedarán ${data.balance - item.pointsPrice}.`, 'Canjear', async () => {
          await post('/me/store/redemptions', { itemId: item.id, idempotencyKey, expectedPoints: item.pointsPrice });
          toast('Canje registrado. El cupón está al final de la página.');
          app.reload();
        }), 'primary');
      redeem.disabled = item.stock === 0 || missing > 0;
      return h('article', { className: 'card product' }, capsule(item.sku), h('h2', {}, item.name), h('p', {}, h('strong', { className: 'price' }, points(item.pointsPrice)), h('span', { className: 'muted' }, item.stock === 1 ? 'Queda 1' : `Quedan ${item.stock}`)), redeem);
    })),
    h('h2', { className: 'section' }, 'Mis cupones'),
    data.coupons.length ? h('ul', { className: 'coupons' }, data.coupons.map(coupon => h('li', {}, h('strong', {}, coupon.itemName), h('code', {}, coupon.id), h('span', { className: 'muted' }, points(coupon.pointsCharged), ', ', time(coupon.createdAt)))))
      : h('p', { className: 'empty' }, 'Aquí aparecerá el código para recoger cada artículo que canjees.')
  ];
}
