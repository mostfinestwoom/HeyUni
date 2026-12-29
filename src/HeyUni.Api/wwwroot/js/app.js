import { ApiError, get, post } from './api.js';
import { avatar, emblem } from './art.js';
import { button, h, link, toast } from './dom.js';
import { access } from './views/access.js';
import { administration } from './views/administration.js';
import { communities, invitation, newCommunity } from './views/communities.js';
import { community } from './views/community.js';
import { library, store } from './views/academics.js';
import { moderation } from './views/moderation.js';
import { credential, ownProfile, password, profile } from './views/profile.js';
import { tutorial } from './views/tutorial.js';

const root = document.getElementById('app');

/** Cada vista recibe el contexto y los fragmentos de la ruta, y devuelve los elementos que mostrar. */
const routes = [
  [/^comunidades$/, communities, 'Comunidades'],
  [/^comunidades\/nueva$/, newCommunity, 'Crear comunidad'],
  [/^c\/([\w-]+)$/, community, 'Comunidad'],
  [/^c\/([\w-]+)\/administrar$/, administration, 'Administrar'],
  [/^c\/([\w-]+)\/moderacion$/, moderation, 'Moderación'],
  [/^invitacion\/([\w-]+)$/, invitation, 'Invitación'],
  [/^tutorial$/, tutorial, 'Tutorial'],
  [/^biblioteca(?:\/([\w-]+))?$/, library, 'Biblioteca'],
  [/^tienda$/, store, 'Tienda'],
  [/^perfil$/, ownProfile, 'Mi perfil'],
  [/^perfil\/credencial$/, credential, 'Credencial'],
  [/^perfil\/contrasena$/, password, 'Contraseña'],
  [/^p\/([\w-]+)$/, profile, 'Perfil']
];

const invited = () => location.hash.startsWith('#/invitacion/');

const app = {
  me: null,
  go(path) { if (location.hash === `#/${path}`) render(); else location.hash = `#/${path}`; },
  reload: () => render(),
  async signedIn() {
    app.me = await get('/me');
    if (invited()) render(); else app.go(localStorage.getItem('tutorial') ? 'comunidades' : 'tutorial');
  }
};

let visit = 0;

async function render() {
  const current = ++visit;
  if (!app.me) {
    try { app.me = await get('/me'); } catch (error) {
      if (current !== visit) return;
      return showAccess(error.status !== 401 ? error.message : invited() ? 'Entra o crea una cuenta para aceptar la invitación.' : '');
    }
  }
  const path = location.hash.replace(/^#\/?/, '') || 'comunidades';
  const [pattern, view, title] = routes.find(([route]) => route.test(path)) ?? [/^/, missing, 'No encontrado'];
  const main = shell(path);
  document.title = `${title} | HeyUni`;
  let content;
  try { content = await view(app, ...path.match(pattern).slice(1)); }
  catch (error) {
    if (!(error instanceof ApiError)) console.error(error);
    if (!app.me) return;
    content = [h('h1', {}, title), h('p', { className: 'error', role: 'alert' }, error instanceof ApiError ? error.message : 'La página no pudo mostrarse.'),
      h('div', { className: 'row' }, button('Reintentar', app.reload), link('Ir a mis comunidades', '#/comunidades', 'button'))];
  }
  // Si la persona ya navegó a otra parte, una respuesta tardía no debe reemplazar la pantalla.
  if (current !== visit) return;
  main.replaceChildren(...[content].flat(Infinity).filter(Boolean));
  main.removeAttribute('aria-busy');
  const heading = main.querySelector('h1');
  heading?.setAttribute('tabindex', '-1');
  heading?.focus({ preventScroll: true });
  scrollTo(0, 0);
}

const missing = () => [h('h1', {}, 'Esta página no existe'), link('Ir a mis comunidades', '#/comunidades', 'button')];

function shell(path) {
  const item = (text, href) => h('a', { href: `#/${href}`, 'aria-current': path.startsWith(href) || (href === 'comunidades' && path.startsWith('c/')) ? 'page' : null }, text);
  const main = h('main', { id: 'main', 'aria-busy': 'true' }, h('p', { className: 'muted' }, 'Cargando…'));
  root.replaceChildren(
    h('header', { className: 'topbar' },
      h('a', { href: '#/comunidades', className: 'brand' }, emblem(34), 'HeyUni'),
      h('nav', { 'aria-label': 'Principal' }, item('Comunidades', 'comunidades'), app.me.university && [item('Biblioteca', 'biblioteca'), item('Tienda', 'tienda')], item('Tutorial', 'tutorial')),
      h('div', { className: 'account' },
        h('a', { href: '#/perfil', className: 'person', 'aria-label': `Mi perfil: ${app.me.alias}` }, avatar(app.me.avatar, app.me.accountId, 36), h('span', {}, app.me.alias)),
        button('Salir', signOut))),
    main);
  return main;
}

async function signOut() {
  try { await post('/auth/logout'); } catch (error) { return toast(error.message); }
  app.me = null;
  history.replaceState(null, '', '/');
  visit++;
  showAccess('');
}

function showAccess(message) {
  document.title = 'HeyUni';
  root.replaceChildren(...access(app, message));
}

addEventListener('hashchange', () => { if (app.me) render(); });
addEventListener('session-lost', event => {
  if (!app.me) return;
  app.me = null;
  visit++;
  document.querySelectorAll('dialog').forEach(open => open.close());
  showAccess(event.detail);
});
render();
