// Punto de entrada: arma el marco (menú y contenido) y elige la pantalla según la dirección.
//
// Las direcciones van después de "#": http://localhost:5173/#/reservas/12. Así cada pantalla
// tiene su dirección, el botón «atrás» del navegador funciona y no hace falta configurar un
// servidor para que las encuentre.

import '@fontsource/barlow/400.css';
import '@fontsource/barlow/500.css';
import '@fontsource/barlow/600.css';
import '@fontsource/barlow-semi-condensed/600.css';
import '@fontsource/barlow-semi-condensed/700.css';
import './estilos.css';

import { cuandoHayaQueCambiarLaClave, cuandoSePierdaLaSesion } from './api.js';
import { crudo, html } from './html.js';
import { logoCancha } from './navegacion.js';
import { actualizarUsuario, cerrarSesion, debeCambiarClave, haySesion, PERMISOS, puede, usuario } from './sesion.js';

import agenda from './paginas/agenda.js';
import clientes from './paginas/clientes.js';
import cuenta from './paginas/cuenta.js';
import disponibilidad from './paginas/disponibilidad.js';
import espacios from './paginas/espacios.js';
import historial from './paginas/historial.js';
import inicio from './paginas/inicio.js';
import login from './paginas/login.js';
import mediosPago from './paginas/medios-pago.js';
import recuperar from './paginas/recuperar.js';
import reservaDetalle from './paginas/reserva-detalle.js';
import reservaNueva from './paginas/reserva-nueva.js';
import reservas from './paginas/reservas.js';
import tarifas from './paginas/tarifas.js';
import turnos from './paginas/turnos.js';
import usuarios from './paginas/usuarios.js';

const rutas = [
  { patron: /^\/login$/, pagina: login, publica: true },
  { patron: /^\/recuperar$/, pagina: recuperar, publica: true }, // RN29: la clave olvidada
  { patron: /^\/$/, pagina: inicio, menu: '/' },
  { patron: /^\/agenda$/, pagina: agenda, menu: '/agenda' },
  { patron: /^\/reservas$/, pagina: reservas, menu: '/reservas' },
  { patron: /^\/reservas\/nueva$/, pagina: reservaNueva, menu: '/reservas' },
  { patron: /^\/reservas\/(\d+)$/, pagina: reservaDetalle, menu: '/reservas' },
  { patron: /^\/disponibilidad$/, pagina: disponibilidad, menu: '/disponibilidad' },
  { patron: /^\/clientes$/, pagina: clientes, menu: '/clientes' },
  { patron: /^\/turnos-fijos$/, pagina: turnos, menu: '/turnos-fijos' },
  { patron: /^\/tarifas$/, pagina: tarifas, menu: '/tarifas' },
  { patron: /^\/espacios$/, pagina: espacios, menu: '/espacios' },
  { patron: /^\/medios-de-pago$/, pagina: mediosPago, menu: '/medios-de-pago' },
  { patron: /^\/usuarios$/, pagina: usuarios, menu: '/usuarios', permiso: PERMISOS.usuarios },
  { patron: /^\/historial$/, pagina: historial, menu: '/historial', permiso: PERMISOS.historial },
  { patron: /^\/cuenta$/, pagina: cuenta, menu: '/cuenta' },
];

const menu = [
  { ruta: '/', texto: 'Inicio' },
  { ruta: '/agenda', texto: 'Agenda' },
  { ruta: '/reservas', texto: 'Reservas' },
  { ruta: '/disponibilidad', texto: 'Disponibilidad' },
  { ruta: '/clientes', texto: 'Clientes' },
  { ruta: '/turnos-fijos', texto: 'Turnos fijos' },
  { separador: true },
  { ruta: '/tarifas', texto: 'Tarifas' },
  { ruta: '/espacios', texto: 'Espacios' },
  { ruta: '/medios-de-pago', texto: 'Medios de pago' },
  { ruta: '/usuarios', texto: 'Usuarios', permiso: PERMISOS.usuarios },
  { ruta: '/historial', texto: 'Historial de cambios', permiso: PERMISOS.historial },
];

const app = document.querySelector('#app');
let mensajeDeLogin = null;

cuandoSePierdaLaSesion((mensaje) => {
  mensajeDeLogin = mensaje;
  const actual = location.hash.slice(1) || '/';
  if (!actual.startsWith('/login')) location.hash = `/login?volver=${encodeURIComponent(actual)}`;
});

// RN29: si la API dice que hay que cambiar la clave (el administrador le puso una temporal mientras
// tenía la sesión abierta), se anota en la sesión y se va a «Mi cuenta».
cuandoHayaQueCambiarLaClave(() => {
  actualizarUsuario({ ...usuario(), debeCambiarClave: true });
  if ((location.hash.slice(1) || '/') !== '/cuenta') location.hash = '/cuenta';
});

function leerDireccion() {
  const completa = location.hash.slice(1) || '/';
  const [camino, texto = ''] = completa.split('?');
  return { camino, consulta: new URLSearchParams(texto), completa };
}

function marco(rutaDelMenu) {
  const u = usuario();
  // Con una clave temporal no hay menú: lo único que se puede hacer es cambiarla (RN29).
  const enlaces = menu
    .filter(() => !debeCambiarClave())
    .filter((m) => m.separador || !m.permiso || puede(m.permiso))
    .map((m) =>
      m.separador
        ? html`<li class="separador" role="presentation"></li>`
        : html`<li><a href="#${m.ruta}" ${m.ruta === rutaDelMenu ? crudo('aria-current="page"') : ''}>${m.texto}</a></li>`,
    );
  return html`<div class="marco">
    <aside class="lateral">
      <a class="marca" href="#/">${logoCancha}<span class="marca-texto">Complejo ATEP<small>Reservas</small></span></a>
      <button type="button" class="boton-menu" aria-expanded="false" aria-controls="menu-principal">Menú</button>
      <nav id="menu-principal" aria-label="Principal"><ul>${enlaces}</ul></nav>
      <div class="cuenta">
        <a class="cuenta-nombre" href="#/cuenta" ${rutaDelMenu === '/cuenta' ? crudo('aria-current="page"') : ''}>
          <strong>${u?.empleado ?? u?.nombreUsuario}</strong>
          <span>${u?.perfil}</span>
        </a>
        <button type="button" class="boton-salir" data-salir>Salir</button>
      </div>
    </aside>
    <main id="contenido" class="contenido" tabindex="-1"></main>
  </div>`;
}

async function mostrar() {
  const { camino, consulta, completa } = leerDireccion();
  const ruta = rutas.find((r) => r.patron.test(camino));

  if (!ruta) {
    location.hash = '/';
    return;
  }
  if (!ruta.publica && !haySesion()) {
    location.hash = `/login?volver=${encodeURIComponent(completa)}`;
    return;
  }
  if (ruta.publica && haySesion()) {
    location.hash = consulta.get('volver') || '/';
    return;
  }

  if (ruta.publica) {
    app.innerHTML = '';
    const mensaje = mensajeDeLogin;
    mensajeDeLogin = null;
    await ruta.pagina(app, { consulta, mensaje });
    return;
  }

  // RN29: con una clave temporal, la única pantalla es «Mi cuenta», hasta cambiarla.
  if (debeCambiarClave() && camino !== '/cuenta') {
    location.hash = '/cuenta';
    return;
  }

  if (ruta.permiso && !puede(ruta.permiso)) {
    location.hash = '/';
    return;
  }

  app.innerHTML = String(marco(ruta.menu));
  engancharMarco();
  const contenido = app.querySelector('#contenido');
  const parametros = camino.match(ruta.patron).slice(1);
  try {
    await ruta.pagina(contenido, { parametros, consulta });
  } catch (error) {
    if (error?.estado === 401) return; // api.js ya mandó al login
    contenido.innerHTML = String(html`<div class="error" role="alert"><p>${error?.message ?? error}</p></div>`);
    console.error(error);
  }
}

function engancharMarco() {
  app.querySelector('[data-salir]').addEventListener('click', () => {
    cerrarSesion();
    location.hash = '/login';
  });
  const boton = app.querySelector('.boton-menu');
  const lateral = app.querySelector('.lateral');
  boton.addEventListener('click', () => {
    const abierto = lateral.classList.toggle('abierto');
    boton.setAttribute('aria-expanded', String(abierto));
  });
}

window.addEventListener('hashchange', mostrar);
mostrar();
