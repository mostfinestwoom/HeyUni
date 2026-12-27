import { get, put } from '../api.js';
import { button, field, form, h, link, select, toast } from '../dom.js';
import { openField } from './communities.js';

const ROLES = [['MEMBER', 'Miembro'], ['MODERATOR', 'Moderador'], ['ADMIN', 'Administrador']];
const STATES = [['ACTIVE', 'Activo'], ['SUSPENDED', 'Suspendido'], ['REMOVED', 'Retirado']];

export async function administration(app, id) {
  const path = `/communities/${id}`, data = await get(`${path}/administration`), settings = data.community;
  const name = h('input', { required: true, minLength: 3, maxLength: 100, value: settings.name });
  const description = h('textarea', { maxLength: 1000, rows: 3, value: settings.description });
  const rules = h('textarea', { required: true, maxLength: 3000, rows: 3, value: settings.rules }), open = openField(settings.open);
  const login = h('input', { required: true, maxLength: 80, autocapitalize: 'none', spellcheck: false }), role = select(ROLES, 'MEMBER');
  const tagName = h('input', { required: true, maxLength: 40 });
  const saved = message => { toast(message); app.reload(); };

  return [
    h('div', { className: 'heading' }, h('h1', {}, `Administrar ${settings.name}`), link('Volver a la comunidad', `#/c/${id}`, 'button')),
    h('section', {}, h('h2', {}, 'Datos y reglas'), form({
      className: 'narrow', submit: 'Guardar cambios', fields: [field('Nombre', name), field('Descripción', description), field('Reglas', rules), open],
      action: async () => {
        await put(path, { name: name.value, description: description.value, rules: rules.value, open: open.firstChild.checked, version: settings.version, offeringId: data.offeringId });
        saved('Cambios guardados.');
      }
    })),
    h('section', {}, h('h2', {}, 'Integrantes'),
      h('div', { className: 'table' }, h('table', {},
        h('thead', {}, h('tr', {}, ['Alias', 'Rol', 'Estado', ''].map(text => h('th', { scope: 'col' }, text)))),
        h('tbody', {}, data.members.map(member => {
          const memberRole = select(ROLES, member.role, { 'aria-label': `Rol de ${member.alias}` }), state = select(STATES, member.state, { 'aria-label': `Estado de ${member.alias}` });
          return h('tr', {}, h('th', { scope: 'row' }, member.alias), h('td', {}, memberRole), h('td', {}, state), h('td', {}, button('Guardar', async event => {
            event.target.disabled = true;
            try { await put(`${path}/members`, { accountId: member.accountId, role: memberRole.value, state: state.value }); toast(`Permisos de ${member.alias} guardados.`); }
            catch (error) { toast(error.message); }
            event.target.disabled = false;
          })));
        })))),
      form({
        className: 'inline', submit: 'Agregar', fields: [field('Agregar por identificador', login), field('Rol', role)],
        action: async () => {
          try { await put(`${path}/members`, { login: login.value, role: role.value, state: 'ACTIVE' }); }
          catch (error) { throw error.status === 404 ? new Error('No hay ninguna cuenta con ese identificador.') : error; }
          saved('Integrante agregado.');
        }
      })),
    h('section', {}, h('h2', {}, 'Etiquetas'),
      h('ul', { className: 'plain-list' }, data.tags.map(tag => h('li', { className: 'row' }, h('span', { className: tag.active ? '' : 'muted' }, tag.active ? tag.name : `${tag.name} (retirada)`),
        button(tag.active ? 'Retirar' : 'Recuperar', async () => {
          try { await put(`${path}/tags`, { id: tag.id, name: tag.name, active: !tag.active }); app.reload(); } catch (error) { toast(error.message); }
        }, 'plain')))),
      form({
        className: 'inline', submit: 'Crear etiqueta', fields: field('Etiqueta nueva', tagName),
        action: async () => { await put(`${path}/tags`, { name: tagName.value, active: true }); saved('Etiqueta creada.'); }
      }))
  ];
}
