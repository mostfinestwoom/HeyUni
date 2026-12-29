const messages = {
  offline: 'No hay conexión con el servidor. Comprueba tu red y vuelve a intentarlo.',
  server_error: 'El servidor no pudo completar la solicitud. Inténtalo de nuevo.',
  invalid_request: 'Revisa los datos y los límites de longitud.',
  session_required: 'La sesión terminó. Vuelve a entrar.',
  invalid_credentials: 'Los datos no coinciden con ninguna cuenta. Revisa también la universidad.',
  too_many_attempts: 'Demasiados intentos seguidos. Espera unos minutos.',
  invalid_university: 'Elige tu universidad de la lista.',
  invalid_card: 'El carnet empieza por un número y tiene de 4 a 20 caracteres.',
  invalid_alias: 'El alias necesita entre 2 y 60 caracteres.',
  invalid_password: 'La contraseña necesita entre 12 y 128 caracteres.',
  wrong_password: 'La contraseña actual no es correcta.',
  invalid_recovery: 'Los datos o el código no son correctos, o el código ya se usó.',
  login_unavailable: 'Ya hay una cuenta con ese carnet en esa universidad. Entra con ella o recupera el acceso.',
  unavailable: 'Este contenido ya no existe o no tienes acceso.',
  last_administrator: 'Debe quedar al menos un administrador. Nombra a otro primero.',
  stale_community: 'Otra persona cambió la comunidad. Recarga para ver la versión actual.',
  stale_profile: 'El perfil cambió en otra ventana. Recarga para ver la versión actual.',
  tag_name_conflict: 'Ya existe una etiqueta con ese nombre, aunque esté retirada.',
  report_already_open: 'Ya tienes un reporte pendiente sobre este contenido.',
  report_resolution_conflict: 'Otra persona ya resolvió este reporte.',
  price_changed: 'El precio cambió. Recarga la tienda antes de canjear.',
  out_of_stock: 'Se agotó.',
  insufficient_points: 'No tienes puntos suficientes.'
};

export class ApiError extends Error {
  constructor(status, code) {
    super(messages[code] ?? messages[status === 409 ? 'stale_community' : status >= 500 ? 'server_error' : 'invalid_request']);
    this.status = status;
    this.code = code;
  }
}

async function request(method, path, body) {
  let response;
  try {
    response = await fetch(`/api${path}`, {
      method, body: body === undefined ? undefined : JSON.stringify(body),
      headers: body === undefined ? {} : { 'Content-Type': 'application/json' }
    });
  } catch { throw new ApiError(0, 'offline'); }
  if (response.status === 204) return null;
  const data = await response.json().catch(() => null);
  if (response.ok) return data;
  const error = new ApiError(response.status, data?.code ?? 'server_error');
  if (error.code === 'session_required') dispatchEvent(new CustomEvent('session-lost', { detail: error.message }));
  throw error;
}

export const get = (path, query) => {
  const values = Object.entries(query ?? {}).filter(([, value]) => value != null && value !== '');
  return request('GET', values.length ? `${path}?${new URLSearchParams(values)}` : path);
};
export const post = (path, body = {}) => request('POST', path, body);
export const put = (path, body = {}) => request('PUT', path, body);
export const remove = path => request('DELETE', path);
