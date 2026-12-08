// La sesión: el token que devuelve POST /api/auth/login y el usuario con sus permisos.
//
// Se guarda en localStorage para no tener que entrar de nuevo al recargar la página. El token
// vence a las 8 horas (RN25); la API también rechaza al usuario que se dio de baja (RN26), y en
// ese caso api.js cierra la sesión. Si el usuario entró con una clave temporal que le puso el
// administrador, tiene que cambiarla antes de hacer cualquier otra cosa (RN29).

const CLAVE = 'atep.sesion';

let sesion = leer();

function leer() {
  try {
    const guardada = JSON.parse(localStorage.getItem(CLAVE) ?? 'null');
    if (!guardada?.token || new Date(guardada.expira) <= new Date()) return null;
    return guardada;
  } catch {
    return null;
  }
}

export function guardarSesion({ token, expira, usuario }) {
  sesion = { token, expira, usuario };
  try {
    localStorage.setItem(CLAVE, JSON.stringify(sesion));
  } catch {
    // Sin localStorage la sesión dura hasta que se recarga la página.
  }
}

export function actualizarUsuario(usuario) {
  if (!sesion) return;
  guardarSesion({ ...sesion, usuario });
}

export function cerrarSesion() {
  sesion = null;
  try {
    localStorage.removeItem(CLAVE);
  } catch {
    // nada que borrar
  }
}

export const haySesion = () => sesion !== null && new Date(sesion.expira) > new Date();
export const token = () => sesion?.token ?? null;
export const usuario = () => sesion?.usuario ?? null;

/** RN29: entró con una clave temporal y lo único que puede hacer es cambiarla, en «Mi cuenta». */
export const debeCambiarClave = () => Boolean(sesion?.usuario?.debeCambiarClave);

/** RN19: ¿el perfil del usuario tiene este permiso? Consultar no pide ninguno. */
export const puede = (permiso) => Boolean(sesion?.usuario?.permisos?.includes(permiso));

export const PERMISOS = {
  clientes: 'CLIENTES_GESTIONAR',
  reservas: 'RESERVAS_GESTIONAR',
  pagos: 'PAGOS_REGISTRAR',
  tarifas: 'TARIFAS_GESTIONAR',
  espacios: 'ESPACIOS_GESTIONAR',
  mediosPago: 'MEDIOS_PAGO_GESTIONAR',
  usuarios: 'USUARIOS_GESTIONAR',
  eventosOficiales: 'EVENTOS_OFICIALES', // RN33: registrar eventos oficiales de ATEP, sin cargo
  historial: 'HISTORIAL_CONSULTAR', // RN31: buscar en el historial de cambios de todo el sistema
};
