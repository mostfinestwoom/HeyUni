import { get } from './api.js';
import { h } from './dom.js';

let options;
/** Una sola petición por visita. Si falla, el siguiente intento vuelve a pedirla. */
export const accessOptions = () => options ??= get('/auth/options').catch(error => { options = null; throw error; });

function picker(blank, choices, value, props) {
  const element = h('select', props, h('option', { value: '' }, blank), choices);
  // Un valor anterior a la lista se conserva hasta que la persona elija otro.
  if (value && ![...element.options].some(option => option.value === value)) element.append(h('option', { value }, value));
  element.value = value ?? '';
  return element;
}

/** Al entrar se envía el código; en el perfil se guarda el nombre. */
export const universityPicker = ({ universities }, key, value, props) =>
  picker(props?.required ? 'Elige tu universidad' : 'Sin indicar', universities.map(item => h('option', { value: item[key] }, item.name)), value, props);

export const careerPicker = ({ careers }, value) =>
  picker('Sin indicar', careers.map(({ area, careers: names }) => h('optgroup', { label: area }, names.map(name => h('option', { value: name }, name)))), value);

const NAMES = ['Búho', 'Colibrí', 'Lince', 'Tucán', 'Delfín', 'Zorro', 'Cometa', 'Volcán', 'Farol', 'Átomo', 'Eclipse', 'Quetzal'];
const TRAITS = ['Curioso', 'Nocturno', 'Paciente', 'Veloz', 'Sereno', 'Insomne', 'Tenaz', 'Errante', 'Audaz', 'Discreto'];
const any = list => list[Math.floor(Math.random() * list.length)];
export const suggestAlias = () => `${any(NAMES)} ${any(TRAITS)} ${10 + Math.floor(Math.random() * 90)}`;
