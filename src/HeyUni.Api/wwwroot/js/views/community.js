import { get, post, put, remove } from '../api.js';
import { avatar } from '../art.js';
import { button, confirm, dialog, field, form, h, link, select, time, toast } from '../dom.js';

export const LEVELS = ['I', 'II', 'III', 'IV', 'V'];
export const person = (accountId, alias, code, size) =>
  h('a', { href: `#/p/${accountId}`, className: 'person' }, avatar(code, accountId, size), h('span', {}, alias));

export async function community(app, id) {
  const path = `/communities/${id}`;
  const [mine, context, tags, report] = await Promise.all([get('/me/communities'), get(`${path}/context`), get(`${path}/tags`), get(`${path}/report`)]);
  const current = mine.find(item => item.id === id);
  const filter = { query: '', order: 'recent', tagId: '' };
  const feed = h('div', { className: 'feed' }), status = h('p', { className: 'muted', role: 'status' });
  const panel = h('aside', { 'aria-label': 'Informe de la jornada' }, daily(report, app.me));
  const more = button('Ver anteriores', () => load(next));
  let next = null, request = 0;

  const refreshReport = async () => { try { panel.replaceChildren(...daily(await get(`${path}/report`), app.me)); } catch { /* el informe anterior sigue siendo útil */ } };

  async function load(cursor) {
    const mineRequest = ++request;
    more.disabled = true;
    if (!cursor) status.textContent = 'Cargando publicaciones…';
    let page;
    try { page = await get(`${path}/posts`, { ...filter, ...cursor }); }
    catch (error) { if (mineRequest === request) { status.textContent = error.message; more.disabled = false; } return; }
    // Al escribir rápido en el buscador, solo cuenta la última respuesta.
    if (mineRequest !== request) return;
    if (!cursor) feed.replaceChildren();
    feed.append(...page.items.map(item => post_(item)));
    status.textContent = feed.children.length ? '' : filter.query || filter.tagId ? 'Ninguna publicación coincide con el filtro.' : 'Nadie ha publicado todavía. Comparte la primera duda.';
    next = page.next;
    more.hidden = !next;
    more.disabled = false;
  }
  const refresh = () => Promise.all([load(null), refreshReport()]);
  const post_ = item => postCard({ app, path, tags, refresh, refreshReport }, item);

  let typing;
  const search = h('input', { type: 'search', maxLength: 200, placeholder: 'Buscar en títulos y contenido', 'aria-label': 'Buscar publicaciones',
    oninput: () => { clearTimeout(typing); typing = setTimeout(() => { filter.query = search.value; load(null); }, 300); } });
  const order = select([['recent', 'Más recientes'], ['score', 'Más útiles']], 'recent', { 'aria-label': 'Orden', onchange: () => { filter.order = order.value; load(null); } });
  const tag = select([['', 'Todas las etiquetas'], ...tags.map(item => [item.id, item.name])], '', { 'aria-label': 'Etiqueta', onchange: () => { filter.tagId = tag.value; load(null); } });

  await load(null);
  return [
    h('div', { className: 'heading' }, h('div', {}, h('h1', {}, current.name),
      context && h('p', { className: 'context' }, `${context.subjectName}, período ${context.termCode}, sección ${context.sectionCode}`), h('p', { className: 'muted' }, current.rules)),
      button('Nueva publicación', () => composer({ path, tags, refresh }), 'primary')),
    h('div', { className: 'columns' },
      h('div', {}, h('div', { className: 'filters' }, search, tags.length > 0 && tag, order), status, feed, more),
      h('div', {}, panel, h('div', { className: 'stack' },
        current.role !== 'MEMBER' && link('Moderar reportes', `#/c/${id}/moderacion`, 'button'),
        current.role === 'ADMIN' && link('Administrar comunidad', `#/c/${id}/administrar`, 'button'),
        button('Salir de la comunidad', () => confirm('Salir de la comunidad',
          'Dejarás de ver sus publicaciones; las tuyas se conservan. Si eres la última persona, se archivará.', 'Salir',
          async () => { await remove(`${path}/membership`); app.go('comunidades'); })))))
  ];
}

/** Cada publicación o comentario de hoy llena una celda. */
export function tank(produced, quota) {
  const cells = Math.min(quota, 30);
  return h('div', { className: 'tank', role: 'meter', 'aria-valuemin': 0, 'aria-valuemax': quota, 'aria-valuenow': Math.min(produced, quota), 'aria-label': 'Cuota de energía' },
    Array.from({ length: cells }, (_, i) => h('span', { className: i < Math.floor(cells * produced / quota) ? 'full' : '' })));
}

function daily(report, me) {
  const missing = report.quota - report.produced;
  return [
    h('h2', {}, 'Energía de hoy'),
    tank(report.produced, report.quota),
    h('p', {}, h('strong', { className: 'figure' }, `${report.produced} / ${report.quota}`), ' ',
      missing <= 0 ? 'Cuota cumplida.' : missing === 1 ? 'Falta un aporte.' : `Faltan ${missing} aportes.`),
    h('details', {}, h('summary', {}, 'Cómo se calcula'),
      h('p', { className: 'muted' }, 'Cada publicación o comentario de hoy suma 1. La cuota es una por integrante, con un mínimo de 5.'),
      h('p', { className: 'muted' }, 'El nivel depende de los votos netos recibidos aquí: II con 3, III con 10, IV con 25 y V con 50.')),
    h('h2', {}, 'Personal destacado'),
    h('ol', { className: 'ranking' }, report.ranking.map(row => h('li', { value: row.place },
      h('span', { className: 'place' }, row.place), person(row.accountId, row.accountId === me.accountId ? `${row.alias} (tú)` : row.alias, row.avatar, 40),
      h('span', { className: 'level', title: `Energía: ${row.energy}` }, `Nivel ${LEVELS[row.level - 1]}`))))
  ];
}

function tagPicker(tags, selected = []) {
  if (!tags.length) return { element: null, value: () => [] };
  const boxes = tags.map(tag => h('input', { type: 'checkbox', value: tag.id, checked: selected.some(item => item.id === tag.id) }));
  return {
    element: h('fieldset', {}, h('legend', {}, 'Etiquetas (hasta 5)'), boxes.map((box, i) => h('label', { className: 'check' }, box, tags[i].name))),
    value: () => boxes.filter(box => box.checked).map(box => box.value)
  };
}

function composer({ path, tags, refresh }, item) {
  const title = h('input', { required: true, minLength: 3, maxLength: 160, value: item?.title ?? '' });
  const body = h('textarea', { required: true, maxLength: 10000, rows: 8, value: item?.body ?? '' });
  const picker = tagPicker(tags, item?.tags);
  // La misma clave en cada reintento evita publicar dos veces si se pierde la respuesta. Al cambiar el texto es otro envío.
  let requestKey = crypto.randomUUID();
  dialog(item ? 'Editar publicación' : 'Nueva publicación', close => {
    const element = form({
      fields: [field('Título', title), field('Contenido', body, 'Cuenta qué intentaste y dónde te atascaste.'), picker.element],
      submit: item ? 'Guardar cambios' : 'Publicar', extra: button('Cancelar', close),
      action: async () => {
        const draft = { title: title.value, body: body.value, tagIds: picker.value() };
        if (item) await put(`${path}/posts/${item.id}`, draft); else await post(`${path}/posts`, { requestKey, ...draft });
        close();
        toast(item ? 'Cambios guardados.' : 'Publicación guardada.');
        await refresh();
      }
    });
    element.addEventListener('input', () => { requestKey = crypto.randomUUID(); });
    return element;
  });
}

const reportDialog = (path, target) => {
  const reason = h('textarea', { required: true, minLength: 3, maxLength: 1000, rows: 3 });
  dialog('Reportar contenido', close => form({
    fields: field('Motivo', reason, 'Solo lo verá el equipo de moderación.'), submit: 'Enviar reporte', extra: button('Cancelar', close),
    action: async () => { await post(`${path}/reports`, { ...target, reason: reason.value }); close(); toast('Reporte enviado.'); }
  }));
};

function postCard(context, item) {
  const { app, path, refresh } = context, active = item.status === 'ACTIVE', own = item.authorAccountId === app.me.accountId;
  const comments = h('div', { className: 'comments', hidden: true });
  const count = total => total === 1 ? '1 comentario' : `${total} comentarios`;
  const toggle = button(active && item.commentCount === 0 ? 'Comentar' : count(item.commentCount), async () => {
    comments.hidden = !comments.hidden;
    toggle.setAttribute('aria-expanded', String(!comments.hidden));
    if (!comments.hidden) await loadComments(context, item, comments, total => { toggle.textContent = count(total); });
  });
  toggle.setAttribute('aria-expanded', 'false');
  return h('article', { className: active ? 'post' : 'post removed' },
    active ? votes(path, item, own) : h('div'),
    h('div', { className: 'post-content' },
      h('h2', {}, item.title), h('p', { className: 'byline' }, person(item.authorAccountId, item.authorAlias, item.authorAvatar, 32), time(item.createdAt)),
      item.body && h('p', { className: 'prose' }, item.body),
      item.tags.length > 0 && h('ul', { className: 'tags', 'aria-label': 'Etiquetas' }, item.tags.map(tag => h('li', {}, tag.name))),
      h('div', { className: 'row' }, toggle,
        active && own && [button('Editar', () => composer(context, item)), button('Eliminar', () => confirm('Eliminar publicación',
          'El texto se borra. Los comentarios existentes se conservan y no se podrán añadir más.', 'Eliminar',
          async () => { await remove(`${path}/posts/${item.id}`); await refresh(); }))],
        active && !own && button('Reportar', () => reportDialog(path, { postId: item.id }), 'plain')),
      comments));
}

function votes(path, item, own) {
  const score = h('span', { className: 'score' }), box = h('div', { className: 'votes', role: 'group', 'aria-label': 'Utilidad' });
  const vote = (value, text, symbol) => {
    const element = button(symbol, async () => {
      up.disabled = down.disabled = true;
      try { Object.assign(item, await put(`${path}/posts/${item.id}/vote`, { value: item.myVote === value ? 0 : value })); }
      catch (error) { toast(error.message); }
      paint();
    });
    element.setAttribute('aria-label', text);
    if (own) element.title = 'No puedes votar tu propia publicación';
    return element;
  };
  const up = vote(1, 'Útil', '▲'), down = vote(-1, 'Menos útil', '▼');
  function paint() {
    score.textContent = item.score;
    up.disabled = down.disabled = own;
    up.setAttribute('aria-pressed', String(item.myVote === 1));
    down.setAttribute('aria-pressed', String(item.myVote === -1));
  }
  paint();
  box.append(up, score, down);
  return box;
}

async function loadComments(context, item, box, changed) {
  const { app, path, refreshReport } = context, base = `${path}/posts/${item.id}/comments`;
  const reload = () => Promise.all([loadComments(context, item, box, changed), refreshReport()]);
  let rows;
  try { rows = await get(base); } catch (error) { return box.replaceChildren(h('p', { className: 'error' }, error.message), button('Reintentar', reload)); }
  changed(rows.filter(row => row.status === 'ACTIVE').length);
  const text = h('textarea', { required: true, maxLength: 5000, rows: 2 });
  box.replaceChildren(...rows.map(row => {
    const active = row.status === 'ACTIVE', own = row.authorAccountId === app.me.accountId;
    return h('article', { className: 'comment' },
      h('p', { className: 'byline' }, person(row.authorAccountId, row.authorAlias, row.authorAvatar, 28), time(row.createdAt), active && row.updatedAt !== row.createdAt && Date.parse(row.updatedAt) - Date.parse(row.createdAt) > 1000 && 'editado'),
      h('p', { className: active ? 'prose' : 'muted' }, active ? row.body : row.status === 'HIDDEN' ? 'Comentario oculto por moderación.' : 'Comentario eliminado.'),
      active && h('div', { className: 'row' }, own ? [button('Editar', () => editComment(path, row, reload), 'plain'),
        button('Eliminar', () => confirm('Eliminar comentario', 'El texto se borra y queda un aviso en su lugar.', 'Eliminar', async () => { await remove(`${path}/comments/${row.id}`); await reload(); }), 'plain')]
        : button('Reportar', () => reportDialog(path, { commentId: row.id }), 'plain')));
  }), ...(item.status === 'ACTIVE' ? [form({
    fields: field('Tu respuesta', text), submit: 'Comentar',
    action: async () => { await post(base, { body: text.value }); await reload(); }
  })] : []));
}

function editComment(path, row, reload) {
  const text = h('textarea', { required: true, maxLength: 5000, rows: 4, value: row.body });
  dialog('Editar comentario', close => form({
    fields: field('Comentario', text), submit: 'Guardar cambios', extra: button('Cancelar', close),
    action: async () => { await put(`${path}/comments/${row.id}`, { body: text.value }); close(); await reload(); }
  }));
}
