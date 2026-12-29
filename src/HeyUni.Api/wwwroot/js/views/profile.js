import { get, put } from '../api.js';
import { avatar, drawAvatar } from '../art.js';
import { decode, encode, shuffle, TRAITS } from '../avatar.js';
import { accessOptions, careerPicker, universityPicker } from '../catalog.js';
import { button, field, form, h, link, time, toast } from '../dom.js';

export async function ownProfile(app) {
  const [data, options] = await Promise.all([get('/me/profile'), accessOptions()]);
  const alias = h('input', { required: true, minLength: 2, maxLength: 60, value: data.alias }), description = h('textarea', { maxLength: 300, rows: 3, value: data.description });
  const university = universityPicker(options, 'name', data.declaredUniversity), career = careerPicker(options, data.declaredCareer);
  return [h('h1', {}, 'Mi perfil'), h('div', { className: 'profile' },
    h('div', { className: 'stack' }, avatar(data.avatar, data.accountId, 200), link('Editar credencial', '#/perfil/credencial', 'button'), link('Cambiar contraseña', '#/perfil/contrasena', 'button')),
    form({
      submit: 'Guardar perfil', fields: [field('Alias', alias, 'No uses tu nombre real.'), field('Descripción', description), field('Universidad', university, 'Lo que muestra tu perfil, sin verificar. No cambia la universidad con la que entras.'), field('Carrera', career)],
      action: async () => {
        await put('/me/profile', { alias: alias.value, description: description.value, declaredUniversity: university.value, declaredCareer: career.value, version: data.version });
        app.me = await get('/me');
        toast('Perfil guardado.');
        app.reload();
      }
    })), await activity(data.accountId)];
}

export async function profile(app, id) {
  if (id === app.me.accountId) return ownProfile(app);
  const data = await get(`/profiles/${id}`);
  return [h('div', { className: 'profile' }, avatar(data.avatar, id, 200), h('div', {},
    h('h1', {}, data.alias), data.description && h('p', { className: 'prose' }, data.description),
    (data.declaredUniversity || data.declaredCareer) && h('p', { className: 'muted' }, [data.declaredCareer, data.declaredUniversity].filter(Boolean).join(', '), '. Dato declarado, sin verificar.'))),
  await activity(id)];
}

async function activity(id) {
  const list = h('div', { className: 'feed' }), empty = h('p', { className: 'empty' }), more = button('Ver anteriores', () => load(next).catch(error => toast(error.message)));
  let next = null;
  async function load(cursor) {
    const page = await get(`/profiles/${id}/activity`, { limit: 10, ...cursor });
    list.append(...page.items.map(item => h('article', { className: 'post' }, h('div', { className: 'post-content' },
      h('h3', {}, link(item.title, `#/c/${item.communityId}`)), h('p', { className: 'byline' }, item.kind === 'POST' ? 'Publicó' : 'Comentó', time(item.createdAt)), h('p', { className: 'prose' }, item.body)))));
    empty.textContent = list.children.length ? '' : 'Sin actividad en las comunidades que compartes.';
    next = page.next;
    more.hidden = !next;
  }
  await load(null);
  return h('section', {}, h('h2', {}, 'Actividad'), empty, list, more);
}

export async function credential(app) {
  const data = await get('/me/profile'), choice = decode(data.avatar, data.accountId);
  const portrait = h('div', { className: 'portrait' });
  const names = TRAITS.map(() => h('output', {}));
  const paint = () => {
    portrait.replaceChildren(drawAvatar(choice, 260));
    names.forEach((name, trait) => { name.textContent = TRAITS[trait][1][choice[trait]][0]; });
  };
  const step = (trait, change, label) => {
    const count = TRAITS[trait][1].length, element = button(change < 0 ? '‹' : '›', () => { choice[trait] = (choice[trait] + change + count) % count; paint(); });
    element.setAttribute('aria-label', `${TRAITS[trait][0]}: ${label}`);
    return element;
  };
  paint();
  return [h('h1', {}, 'Editar credencial'), h('div', { className: 'profile' }, portrait, form({
    submit: 'Guardar credencial',
    fields: h('div', { className: 'traits' }, TRAITS.map(([title], trait) => h('div', { className: 'trait' }, h('span', {}, title), step(trait, -1, 'anterior'), names[trait], step(trait, 1, 'siguiente')))),
    extra: [button('Generar al azar', () => {
      choice.splice(0, choice.length, ...shuffle({ int: bound => Math.floor(Math.random() * bound) }));
      paint();
    }), link('Cancelar', '#/perfil', 'button')],
    action: async () => { await put('/me/avatar', { avatar: encode(choice) }); app.me = await get('/me'); toast('Credencial guardada.'); app.go('perfil'); }
  }))];
}

export function password(app) {
  const secret = (autocomplete, minLength) => h('input', { type: 'password', required: true, maxLength: 128, minLength, autocomplete });
  const current = secret('current-password', 0), fresh = secret('new-password', 12), repeat = secret('new-password', 12);
  return [h('h1', {}, 'Cambiar contraseña'), form({
    className: 'narrow', submit: 'Cambiar contraseña', extra: link('Cancelar', '#/perfil', 'button'),
    fields: [field('Contraseña actual', current), field('Contraseña nueva', fresh, 'Doce caracteres o más.'), field('Repite la contraseña nueva', repeat)],
    action: async () => {
      if (fresh.value !== repeat.value) throw new Error('Las contraseñas nuevas no coinciden.');
      await put('/me/password', { current: current.value, replacement: fresh.value });
      toast('Contraseña cambiada. Las demás sesiones se cerraron.');
      app.go('perfil');
    }
  })];
}
