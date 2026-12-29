import { get, post, put } from '../api.js';
import { button, field, form, h, link, toast } from '../dom.js';

const roles = { ADMIN: 'Administras esta comunidad', MODERATOR: 'Moderas esta comunidad' };

export async function communities(app) {
  const [mine, open] = await Promise.all([get('/me/communities'), get('/communities')]);
  return [
    h('div', { className: 'heading' }, h('h1', {}, 'Comunidades'), link('Crear comunidad', '#/comunidades/nueva', 'button primary')),
    mine.length === 0 && h('p', { className: 'empty' }, 'Todavía no perteneces a ninguna. Únete a una abierta o crea la tuya.'),
    h('div', { className: 'cards' }, mine.map(item => h('article', { className: 'card' },
      h('h2', {}, link(item.name, `#/c/${item.id}`, 'cover-link')), h('p', {}, item.description || 'Sin descripción.'),
      roles[item.role] && h('p', { className: 'notice' }, roles[item.role])))),
    h('h2', { className: 'section' }, 'Abiertas para unirse'),
    open.length === 0 && h('p', { className: 'empty' }, 'No hay más comunidades abiertas por ahora.'),
    h('div', { className: 'cards' }, open.map(item => h('article', { className: 'card' },
      h('h3', {}, item.name), h('p', {}, item.description || 'Sin descripción.'), h('p', { className: 'muted' }, `Reglas: ${item.rules}`),
      h('div', { className: 'row' }, button('Unirme', async event => {
        event.target.disabled = true;
        try { await put(`/communities/${item.id}/membership`); app.go(`c/${item.id}`); }
        catch (error) { event.target.disabled = false; toast(error.message); }
      }, 'primary'), h('span', { className: 'muted' }, item.members === 1 ? '1 integrante' : `${item.members} integrantes`)))))
  ];
}

/** Entrar es decisión de quien recibe el enlace: abrirlo no lo une a nada. */
export const invitation = (app, code) => [h('h1', {}, 'Te invitaron a una comunidad'), form({
  className: 'narrow', submit: 'Unirme', extra: link('Ahora no', '#/comunidades', 'button'),
  fields: h('p', {}, 'Si te unes, sus integrantes verán tu alias, tu perfil y lo que publiques en ella.'),
  action: async () => {
    let joined;
    try { joined = await post('/invitations', { code }); }
    catch (error) { throw error.status === 404 ? new Error('Esta invitación ya no sirve o no puedes usarla. Pide un enlace nuevo a quien te invitó.') : error; }
    app.go(`c/${joined.id}`);
  }
})];

export const openField = checked => h('label', { className: 'check' }, h('input', { type: 'checkbox', name: 'open', checked }), 'Abierta: cualquiera puede encontrarla y unirse');

export function newCommunity(app) {
  const name = h('input', { required: true, minLength: 3, maxLength: 100 }), description = h('textarea', { maxLength: 1000, rows: 3 });
  const rules = h('textarea', { required: true, maxLength: 3000, rows: 3, value: 'Respeto y participación constructiva.' }), open = openField(true);
  return [h('h1', {}, 'Crear comunidad'), form({
    className: 'narrow', submit: 'Crear comunidad', extra: link('Cancelar', '#/comunidades', 'button'),
    fields: [field('Nombre', name), field('Descripción (opcional)', description), field('Reglas', rules), open],
    action: async () => {
      const created = await post('/communities', { name: name.value, description: description.value, rules: rules.value, open: open.firstChild.checked });
      app.go(`c/${created.id}`);
    }
  })];
}
