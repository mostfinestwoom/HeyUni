import { get, post } from '../api.js';
import { emblem } from '../art.js';
import { button, field, form, h } from '../dom.js';
import { intro, introPending, MOTTO, treeBackdrop } from '../intro.js';

const input = (name, props) => h('input', { name, required: true, ...props });
const loginInput = () => input('login', { autocomplete: 'username', autocapitalize: 'none', spellcheck: false, maxLength: 80 });
const newPassword = () => input('password', { type: 'password', autocomplete: 'new-password', minLength: 12, maxLength: 128 });

export function access(app, message) {
  const tree = treeBackdrop(), panel = h('div', { className: 'access-panel' });
  const page = h('main', { className: 'access' },
    h('div', { className: 'access-identity' }, emblem(64), h('div', {}, h('h1', {}, 'HeyUni'), h('p', { className: 'motto' }, MOTTO))),
    h('p', { className: 'lead' }, 'Resuelve dudas con estudiantes de cualquier universidad. Cada aporte suma a la cuota de tu comunidad.'), panel);
  const show = (...content) => { panel.replaceChildren(...content); panel.querySelector('input')?.focus(); };

  const signIn = (login = '', notice = message) => {
    const name = loginInput(), secret = input('password', { type: 'password', autocomplete: 'current-password' });
    name.value = login;
    const demo = h('div', { className: 'demo' });
    show(h('h2', {}, 'Entrar'), notice && h('p', { className: 'notice', role: 'status' }, notice),
      form({
        fields: [field('Identificador', name), field('Contraseña', secret)], submit: 'Entrar',
        extra: [button('Crear una cuenta', register), button('Olvidé mi contraseña', recover, 'plain')],
        action: async () => { await post('/auth/login', { login: name.value, password: secret.value }); await app.signedIn(); }
      }), demo);
    if (login) secret.focus();
    get('/auth/options').then(options => options.demo && demo.replaceChildren(form({
      fields: h('p', { className: 'muted' }, 'También puedes mirar sin registrarte, con una cuenta y datos ficticios.'), submit: 'Entrar como invitado',
      action: async () => { await post('/auth/demo'); await app.signedIn(); }
    }))).catch(() => { /* sin esta opción se puede entrar igual */ });
  };

  const register = () => {
    const alias = input('alias', { minLength: 2, maxLength: 60, autocomplete: 'nickname' }), name = loginInput(), secret = newPassword(), repeat = newPassword();
    const university = h('input', { maxLength: 120 }), career = h('input', { maxLength: 120 });
    show(h('h2', {}, 'Crear una cuenta'), form({
      fields: [field('Alias', alias, 'Es el nombre que verán los demás.'),
        field('Identificador', name, 'Solo para entrar. Letras sin tilde, números, puntos, guiones o @.'),
        field('Contraseña', secret, 'Doce caracteres o más.'), field('Repite la contraseña', repeat),
        field('Universidad (opcional)', university), field('Carrera (opcional)', career)],
      submit: 'Crear cuenta', extra: button('Volver', () => signIn('', '')),
      action: async () => {
        if (secret.value !== repeat.value) throw new Error('Las contraseñas no coinciden.');
        const created = await post('/auth/register', { login: name.value, password: secret.value, alias: alias.value, declaredUniversity: university.value, declaredCareer: career.value });
        recoveryCode(created.recoveryCode, name.value, 'Cuenta creada');
      }
    }));
  };

  const recover = () => {
    const name = loginInput(), code = input('code', { autocomplete: 'off', spellcheck: false, className: 'code' }), secret = newPassword();
    show(h('h2', {}, 'Recuperar el acceso'), form({
      fields: [field('Identificador', name), field('Código de recuperación', code, 'El que guardaste al crear la cuenta.'), field('Contraseña nueva', secret, 'Doce caracteres o más.')],
      submit: 'Cambiar contraseña', extra: button('Volver', () => signIn('', '')),
      action: async () => {
        const next = await post('/auth/recover', { login: name.value, code: code.value, replacement: secret.value });
        recoveryCode(next.code, name.value, 'Contraseña cambiada');
      }
    }));
  };

  const recoveryCode = (code, login, title) => {
    const copied = h('span', { role: 'status', className: 'muted' });
    show(h('h2', {}, title), h('p', {}, 'Guarda este código. Es la única forma de recuperar la cuenta si olvidas la contraseña, y no se volverá a mostrar.'),
      h('p', { className: 'recovery-code' }, code),
      h('div', { className: 'row' }, button('Copiar código', async () => {
        try { await navigator.clipboard.writeText(code); copied.textContent = 'Copiado.'; } catch { copied.textContent = 'Selecciónalo y cópialo a mano.'; }
      }), button('Ya lo guardé', () => signIn(login, ''), 'primary'), copied));
  };

  signIn();
  if (!introPending()) {
    requestAnimationFrame(() => tree.show());
    return [tree.canvas, page];
  }
  page.inert = true;
  page.classList.add('waiting');
  return [tree.canvas, page, intro(tree, () => {
    page.inert = false;
    page.classList.remove('waiting');
    panel.querySelector('input')?.focus();
  })];
}
