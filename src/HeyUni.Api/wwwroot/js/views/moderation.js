import { get, post } from '../api.js';
import { button, dialog, field, form, h, link, select, time, toast } from '../dom.js';

const STATUS = [['OPEN', 'Pendientes'], ['RESOLVED', 'Resueltos'], ['DISMISSED', 'Descartados']];
const CONTENT = { HIDDEN: 'El contenido ya está oculto.', DELETED: 'Su autor eliminó el contenido.' };

export async function moderation(app, id) {
  const path = `/communities/${id}/reports`, list = h('div', { className: 'feed' }), status = h('p', { className: 'empty', role: 'status' });
  const filter = select(STATUS, 'OPEN', { 'aria-label': 'Estado de los reportes', onchange: () => load(null).catch(error => toast(error.message)) });
  const more = button('Ver más', () => load(next).catch(error => toast(error.message)));
  let next = null;

  async function load(cursor) {
    const page = await get(path, { status: filter.value, limit: 10, ...cursor });
    if (!cursor) list.replaceChildren();
    list.append(...page.items.map(card));
    status.textContent = list.children.length ? '' : filter.value === 'OPEN' ? 'No hay reportes pendientes.' : 'No hay reportes en este estado.';
    next = page.next;
    more.hidden = !next;
  }

  const resolve = (report, title, hide) => {
    const note = h('textarea', { required: true, minLength: 3, maxLength: 1000, rows: 3 });
    dialog(title, close => form({
      fields: field('Motivo de la decisión', note, 'Queda en el registro de moderación.'), submit: title, extra: button('Cancelar', close),
      action: async () => {
        try { await post(`${path}/${report.id}/resolution`, { decision: hide ? 'RESOLVED' : 'DISMISSED', note: note.value, hide }); }
        catch (error) { if (error.status !== 409) throw error; toast(error.message); }
        close();
        await load(null);
      }
    }));
  };

  const card = report => h('article', { className: 'post report' }, h('div', { className: 'post-content' },
    h('h2', {}, report.postId ? 'Publicación reportada' : 'Comentario reportado'),
    h('p', { className: 'byline' }, `Lo reportó ${report.reporterAlias}`, time(report.createdAt)), h('p', {}, report.reason),
    h('blockquote', {}, h('p', { className: 'prose' }, report.content ?? CONTENT[report.contentStatus] ?? 'El contenido ya no está disponible.'), h('footer', { className: 'muted' }, report.contentAuthorAlias)),
    report.status === 'OPEN' && h('div', { className: 'row' },
      button('Ocultar contenido', () => resolve(report, 'Ocultar contenido', true), 'danger'), button('Descartar reporte', () => resolve(report, 'Descartar reporte', false)))));

  await load(null);
  return [h('div', { className: 'heading' }, h('h1', {}, 'Moderar reportes'), link('Volver a la comunidad', `#/c/${id}`, 'button')),
    h('div', { className: 'filters' }, filter), status, list, more];
}
