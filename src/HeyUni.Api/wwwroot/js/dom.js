/**
 * Crea un elemento. Los hijos de tipo texto se insertan como texto, nunca como HTML:
 * lo que escriba un usuario no puede convertirse en código.
 */
function fill(element, props, children) {
  for (const [name, value] of Object.entries(props ?? {})) {
    if (value == null) continue;
    if (name.startsWith('on')) element.addEventListener(name.slice(2), value);
    else if (name in element && !(element instanceof SVGElement) && name !== 'list') element[name] = value;
    else if (value !== false) element.setAttribute(name, value === true ? '' : value);
  }
  element.append(...children.flat(Infinity).filter(child => child != null && child !== false));
  return element;
}

export const h = (tag, props, ...children) => fill(document.createElement(tag), props, children);
export const svg = (tag, props, ...children) => fill(document.createElementNS('http://www.w3.org/2000/svg', tag), props, children);

export const button = (text, onclick, className = '') => h('button', { type: 'button', className, onclick }, text);
export const link = (text, href, className = '') => h('a', { href, className }, text);

export async function copy(text) {
  try { await navigator.clipboard.writeText(text); return 'Copiado.'; } catch { return 'Selecciónalo y cópialo a mano.'; }
}

let toastTimer;
export function toast(message) {
  const element = document.getElementById('toast');
  element.textContent = message;
  element.classList.add('visible');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => element.classList.remove('visible'), 5000);
}

let fieldId = 0;
/** Etiqueta, control y ayuda enlazados para los lectores de pantalla. */
export function field(label, control, hint) {
  control.id ||= `campo-${++fieldId}`;
  if (hint) control.setAttribute('aria-describedby', `${control.id}-ayuda`);
  return h('div', { className: 'field' }, h('label', { htmlFor: control.id }, label), control,
    hint && h('small', { id: `${control.id}-ayuda` }, hint));
}

export function select(options, value, props) {
  const element = h('select', props, options.map(([key, text]) => h('option', { value: key }, text)));
  element.value = value;
  return element;
}

/** Formulario que bloquea el envío doble y muestra el error junto al botón. */
export function form({ fields, submit, action, extra, className = '' }) {
  const error = h('p', { className: 'error', role: 'alert' });
  const send = h('button', { type: 'submit', className: 'primary' }, submit);
  return h('form', {
    className: `form ${className}`,
    onsubmit: async event => {
      event.preventDefault();
      error.textContent = '';
      send.disabled = true;
      try { await action(); } catch (failure) { error.textContent = failure.message; } finally { send.disabled = false; }
    }
  }, fields, h('div', { className: 'row' }, send, extra), error);
}

/** Diálogo nativo: gestiona el foco y la tecla Escape por sí solo. */
export function dialog(title, content) {
  const element = h('dialog', { onclose: () => element.remove() }, h('h2', {}, title), content(() => element.close()));
  element.setAttribute('aria-label', title);
  document.body.append(element);
  element.showModal();
}

export const confirm = (title, text, accept, action) => dialog(title, close => form({
  fields: [h('p', {}, text)], submit: accept, extra: button('Cancelar', close),
  action: async () => { await action(); close(); }
}));

const dates = new Intl.DateTimeFormat('es', { dateStyle: 'medium', timeStyle: 'short' });
const relative = new Intl.RelativeTimeFormat('es', { numeric: 'auto' });
export function time(iso) {
  const date = new Date(iso), minutes = Math.round((date - Date.now()) / 60000);
  const text = minutes > -60 ? relative.format(minutes, 'minute')
    : minutes > -1440 ? relative.format(Math.round(minutes / 60), 'hour')
    : minutes > -10080 ? relative.format(Math.round(minutes / 1440), 'day') : dates.format(date);
  return h('time', { dateTime: iso, title: dates.format(date) }, text);
}
