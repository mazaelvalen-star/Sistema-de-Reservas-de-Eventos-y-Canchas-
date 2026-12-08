// Todos los pedidos a la API pasan por acá: agrega el token, convierte la respuesta en JSON
// y, si algo sale mal, lanza un ErrorApi con el mensaje que manda la API.

import { cerrarSesion, token } from './sesion.js';

export class ErrorApi extends Error {
  constructor(estado, cuerpo) {
    super(mensajeDe(estado, cuerpo));
    this.estado = estado;
    this.regla = cuerpo?.regla ?? null; // por ejemplo "RN01"
    this.datos = cuerpo?.datos ?? null; // en RN01: { conflictos, alternativas }
    this.campos = cuerpo?.errors ?? null; // errores de validación (400), campo por campo
  }
}

function mensajeDe(estado, cuerpo) {
  if (cuerpo?.errors) return 'Revisá los datos marcados.';
  if (cuerpo?.detail) return cuerpo.detail;
  if (estado === 0) return 'No se pudo conectar con la API. ¿Está corriendo en http://localhost:5080?';
  if (estado === 403) return 'Tu perfil no tiene permiso para hacer esto.';
  if (estado >= 500) return 'La API tuvo un error inesperado. Revisá la consola donde corre.';
  return cuerpo?.title ?? `La API respondió ${estado}.`;
}

let alPerderSesion = () => {};
/** main.js avisa qué hacer cuando la API rechaza el token: volver al login. */
export const cuandoSePierdaLaSesion = (funcion) => {
  alPerderSesion = funcion;
};

let alTenerQueCambiarLaClave = () => {};
/** main.js avisa qué hacer cuando la API pide cambiar la clave temporal (RN29): ir a «Mi cuenta». */
export const cuandoHayaQueCambiarLaClave = (funcion) => {
  alTenerQueCambiarLaClave = funcion;
};

export async function api(metodo, ruta, cuerpo) {
  const encabezados = { Accept: 'application/json' };
  if (cuerpo !== undefined) encabezados['Content-Type'] = 'application/json';
  if (token()) encabezados.Authorization = `Bearer ${token()}`;

  let respuesta;
  try {
    respuesta = await fetch(`/api${ruta}`, {
      method: metodo,
      headers: encabezados,
      body: cuerpo === undefined ? undefined : JSON.stringify(cuerpo),
    });
  } catch {
    throw new ErrorApi(0, null);
  }

  const texto = await respuesta.text();
  let datos = null;
  if (texto) {
    try {
      datos = JSON.parse(texto);
    } catch {
      datos = null;
    }
  }

  if (respuesta.ok) return datos;

  // 401 con un token: venció, o el usuario se dio de baja (RN26). En el login, 401 es
  // usuario o clave incorrectos, y eso lo muestra la pantalla de login.
  if (respuesta.status === 401 && !ruta.startsWith('/auth/login')) {
    cerrarSesion();
    alPerderSesion(datos?.detail ?? 'La sesión venció. Volvé a iniciar sesión.');
  }
  // RN29: con una clave temporal, la API no deja hacer nada más que cambiarla.
  if (respuesta.status === 403 && datos?.regla === 'CAMBIAR_CLAVE') alTenerQueCambiarLaClave();
  throw new ErrorApi(respuesta.status, datos);
}

export const get = (ruta) => api('GET', ruta);
export const post = (ruta, cuerpo) => api('POST', ruta, cuerpo ?? {});
export const put = (ruta, cuerpo) => api('PUT', ruta, cuerpo ?? {});
export const borrar = (ruta) => api('DELETE', ruta);

/** Arma "?desde=...&estado=..." sin los valores vacíos. */
export function consulta(parametros) {
  const p = new URLSearchParams();
  for (const [clave, valor] of Object.entries(parametros)) {
    if (valor !== undefined && valor !== null && valor !== '') p.set(clave, valor);
  }
  const texto = p.toString();
  return texto ? `?${texto}` : '';
}
