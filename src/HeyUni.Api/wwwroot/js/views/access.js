import { post } from '../api.js';
import { emblem } from '../art.js';
import { accessOptions, careerPicker, suggestAlias, universityPicker } from '../catalog.js';
import { button, copy, field, form, h } from '../dom.js';
import { intro, introPending, MOTTO, treeBackdrop } from '../intro.js';

const input = (name, props) => h('input', { name, required: true, ...props });
const loginInput = props => input('username', { autocomplete: 'username', autocapitalize: 'none', spellcheck: false, ...props });
const newPassword = () => input('password', { type: 'password', autocomplete: 'new-password', minLength: 12, maxLength: 128 });

/** Universidad y carnet, o el identificador libre de las cuentas creadas antes de que se pidiera el carnet. */
function identity(options, known, hint) {
  if (known.login != null) {
    const login = loginInput({ maxLength: 80, value: known.login });
    return { fields: field('Identificador', login), value: () => ({ login: login.value }), keep() {} };
  }
  const university = universityPicker(options, 'code', known.university ?? localStorage.getItem('university'), { name: 'university', required: true });
  const card = loginInput({ maxLength: 30, value: known.studentCard ?? '' });
  return {
    fields: [field('Universidad', university), field('Número de carnet', card, hint)],
    value: () => ({ university: university.value, studentCard: card.value }),
    keep: () => localStorage.setItem('university', university.value)
  };
}

export function access(app, message) {
  const tree = treeBackdrop(), panel = h('div', { className: 'access-panel' });
  const page = h('main', { className: 'access' },
    h('div', { className: 'access-identity' }, emblem(64), h('div', {}, h('h1', {}, 'HeyUni'), h('p', { className: 'motto' }, MOTTO))),
    h('p', { className: 'lead' }, 'Resuelve dudas con estudiantes de cualquier universidad de Nicaragua. Cada aporte suma a la cuota de tu comunidad.'), panel);
  const focus = () => [...panel.querySelectorAll('form:not(.guest) :is(input, select)')].find(control => !control.value)?.focus();
  const show = (...content) => { panel.replaceChildren(...content.filter(Boolean)); focus(); };
  let options;

  const signIn = (known = {}, notice = message) => {
    const who = identity(options, known), secret = input('password', { type: 'password', autocomplete: 'current-password' });
    show(h('h2', {}, 'Entrar'), notice && h('p', { className: 'notice', role: 'status' }, notice),
      options.demo && h('div', { className: 'demo' }, form({
        className: 'guest', fields: h('p', {}, '¿Es tu primera visita? Mira sin registrarte, con una cuenta y datos ficticios.'), submit: 'Entrar como invitado',
        action: async () => { await post('/auth/demo'); await app.signedIn(); }
      })),
      form({
        fields: [who.fields, field('Contraseña', secret)], submit: 'Entrar',
        extra: [button('Crear una cuenta', register), button('Olvidé mi contraseña', () => recover(known.login == null ? {} : { login: '' }), 'plain'),
          known.login == null ? button('Entrar con identificador', () => signIn({ login: '' }, ''), 'plain') : button('Entrar con carnet', () => signIn({}, ''), 'plain')],
        action: async () => { await post('/auth/login', { ...who.value(), password: secret.value }); who.keep(); await app.signedIn(); }
      }));
  };

  const register = () => {
    const alias = input('alias', { minLength: 2, maxLength: 60, autocomplete: 'off' }), secret = newPassword(), repeat = newPassword(), career = careerPicker(options);
    const who = identity(options, {}, 'No aparece en tu perfil ni lo ven los moderadores. Sirve para entrar. Quien administra HeyUni puede consultarlo para revisar un caso y comunicarlo a tu universidad.');
    show(h('h2', {}, 'Crear una cuenta'), form({
      fields: [field('Alias', alias, 'Es lo que verán los demás. No uses tu nombre real.'),
        h('div', { className: 'row' }, button('Sugerir un alias', () => { alias.value = suggestAlias(); })),
        who.fields, field('Carrera (opcional)', career),
        field('Contraseña', secret, 'Doce caracteres o más. No uses la de tu universidad.'), field('Repite la contraseña', repeat)],
      submit: 'Crear cuenta', extra: button('Volver', () => signIn({}, '')),
      action: async () => {
        if (secret.value !== repeat.value) throw new Error('Las contraseñas no coinciden.');
        const created = await post('/auth/register', { ...who.value(), password: secret.value, alias: alias.value, career: career.value });
        who.keep();
        recoveryCode(created.recoveryCode, who.value(), 'Cuenta creada');
      }
    }));
  };

  const recover = known => {
    const who = identity(options, known), code = input('code', { autocomplete: 'off', spellcheck: false, className: 'code' }), secret = newPassword();
    show(h('h2', {}, 'Recuperar el acceso'), form({
      fields: [who.fields, field('Código de recuperación', code, 'El que guardaste al crear la cuenta.'), field('Contraseña nueva', secret, 'Doce caracteres o más.')],
      submit: 'Cambiar contraseña', extra: button('Volver', () => signIn(known, '')),
      action: async () => {
        const next = await post('/auth/recover', { ...who.value(), code: code.value, replacement: secret.value });
        recoveryCode(next.code, who.value(), 'Contraseña cambiada');
      }
    }));
  };

  const recoveryCode = (code, known, title) => {
    const copied = h('span', { role: 'status', className: 'muted' });
    show(h('h2', {}, title), h('p', {}, 'Guarda este código. Es la única forma de recuperar la cuenta si olvidas la contraseña, y no se volverá a mostrar.'),
      h('p', { className: 'recovery-code' }, code),
      h('div', { className: 'row' }, button('Copiar código', async () => { copied.textContent = await copy(code); }),
        button('Ya lo guardé', () => signIn(known, ''), 'primary'), copied));
  };

  const start = async () => {
    show(h('p', { className: 'muted' }, 'Cargando…'));
    try { options = await accessOptions(); } catch (error) { return show(h('p', { className: 'error', role: 'alert' }, error.message), button('Reintentar', start)); }
    signIn();
  };

  start();
  if (!introPending()) {
    requestAnimationFrame(() => tree.show());
    return [tree.canvas, page];
  }
  page.inert = true;
  page.classList.add('waiting');
  return [tree.canvas, page, intro(tree, () => {
    page.inert = false;
    page.classList.remove('waiting');
    focus();
  })];
}
