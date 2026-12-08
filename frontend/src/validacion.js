// Validación de los formularios mientras se escribe (corrección de la cátedra, 01/12/2026).
//
// Cada campo dice qué acepta con el atributo data-validar:
//   <input name="dni" data-validar="dni" />
// y validarEnVivo(form) hace el resto:
//   · en los campos de números (DNI, teléfono, ticket, montos) no se puede escribir ni pegar una
//     letra: se saca en el momento y aparece un aviso debajo del campo, «Lleva solo números»;
//   · en los nombres pasa lo mismo con los números y los símbolos;
//   · al salir del campo, y al guardar, se controla el dato entero y el mensaje dice qué está mal.
// Las expresiones regulares son las mismas que usa la API (src/AtepReservas.Api/DTOs/Validaciones.cs)
// y que controla la base con sus CHECK. Si alguien se saltea la pantalla, la API lo frena igual.

const letras = '\\p{L}\\p{M}';

/**
 * Las reglas de cada tipo de campo.
 *   permitido: los caracteres que se pueden escribir (lo demás se borra al escribirlo)
 *   aviso:     qué se avisa cuando se borra algo
 *   patron:    cómo tiene que ser el dato completo
 *   mensaje:   qué se muestra si no cumple el patrón
 */
export const REGLAS = {
  dni: {
    permitido: /[0-9]/,
    aviso: 'El DNI lleva solo números, sin puntos.',
    patron: /^[0-9]{7,8}$/,
    mensaje: 'El DNI son 7 u 8 números, sin puntos ni espacios.',
    teclado: 'numeric',
    largo: 8,
  },
  telefono: {
    permitido: /[0-9]/,
    aviso: 'El teléfono lleva solo números, sin espacios ni guiones.',
    patron: /^[0-9]{7,15}$/,
    mensaje: 'El teléfono son entre 7 y 15 números, con la característica (por ejemplo, 3815550001).',
    teclado: 'tel',
    largo: 15,
  },
  ticket: {
    permitido: /[0-9-]/,
    aviso: 'El ticket lleva solo números (y, si tiene, un guion).',
    patron: /^[0-9]{1,8}(-[0-9]{1,8})?$/,
    mensaje: 'El número de ticket lleva solo números, por ejemplo 5091 o 0001-00005091.',
    teclado: 'numeric',
    largo: 17,
  },
  codigo: {
    permitido: /[0-9]/,
    aviso: 'El código lleva solo números.',
    patron: /^[0-9]{6}$/,
    mensaje: 'El código son los 6 números que te llegaron por email.',
    teclado: 'numeric',
    largo: 6,
  },
  // Cantidades y montos en pesos, sin centavos: invitados, capacidad, precios, pagos.
  entero: {
    permitido: /[0-9]/,
    aviso: 'Este dato lleva solo números.',
    patron: /^[0-9]+$/,
    mensaje: 'Escribí un número.',
    teclado: 'numeric',
    largo: 9,
  },
  nombre: {
    permitido: new RegExp(`[${letras} '’.\\-]`, 'u'),
    aviso: 'Este dato lleva solo letras (y, si hace falta, espacios, apóstrofo, punto o guion).',
    patron: new RegExp(`^\\p{L}[${letras} '’.\\-]*$`, 'u'),
    mensaje: 'Escribí solo letras: sin números ni símbolos.',
  },
  cargo: {
    permitido: new RegExp(`[${letras} '’.,/\\-]`, 'u'),
    aviso: 'El cargo lleva solo letras.',
    patron: new RegExp(`^\\p{L}[${letras} '’.,/\\-]*$`, 'u'),
    mensaje: 'Escribí el cargo con letras: sin números ni símbolos.',
  },
  // Calle, barrio, localidad, nombres de espacios y de medios de pago, tipo de evento.
  texto: {
    permitido: new RegExp(`[${letras}0-9 '’.,°º/()\\-]`, 'u'),
    aviso: 'Ese carácter no se acepta: usá letras, números y signos comunes.',
    patron: new RegExp(`^[\\p{L}0-9][${letras}0-9 '’.,°º/()\\-]*$`, 'u'),
    mensaje: 'Usá letras, números y signos comunes (punto, coma, guion, barra, °).',
  },
  numeroPuerta: {
    permitido: /[0-9sSnN/ bBiI]/,
    aviso: 'El número de la puerta lleva solo números (o S/N).',
    patron: /^([0-9]{1,6}( ?[Bb][Ii][Ss])?|[Ss] ?\/ ?[Nn])$/,
    mensaje: 'Escribí el número de la puerta, o S/N si no tiene.',
    largo: 10,
  },
  pisoDepto: {
    permitido: new RegExp(`[${letras}0-9 °º.\\-/]`, 'u'),
    aviso: 'Ese carácter no se acepta en el piso y departamento.',
    patron: new RegExp(`^[\\p{L}0-9][${letras}0-9 °º.\\-/]*$`, 'u'),
    mensaje: 'El piso y departamento llevan letras y números, por ejemplo «2° B».',
  },
  codigoPostal: {
    permitido: /[0-9A-Za-z]/,
    aviso: 'El código postal lleva números (y las letras del CPA).',
    patron: /^([0-9]{4}|[A-Za-z][0-9]{4}[A-Za-z]{3})$/,
    mensaje: 'El código postal son 4 números (4000) o el CPA de 8 caracteres (T4000ABC).',
    largo: 8,
  },
  nroAfiliado: {
    permitido: /[0-9A-Za-z/-]/,
    aviso: 'El número de afiliado lleva letras y números, sin espacios.',
    patron: /^[A-Za-z0-9]+([/-][A-Za-z0-9]+)*$/,
    mensaje: 'El número de afiliado lleva letras y números, separados como mucho por guiones o barras.',
    largo: 20,
  },
  email: {
    permitido: /\S/,
    aviso: 'El email no lleva espacios.',
    patron: /^[^@\s]+@[^@\s]+\.[^@\s]+$/,
    mensaje: 'El email no tiene un formato válido (por ejemplo, nombre@gmail.com).',
  },
  usuario: {
    permitido: /[A-Za-z0-9._-]/,
    aviso: 'El nombre de usuario lleva letras sin tildes, números, puntos o guiones.',
    patron: /^[A-Za-z0-9._-]{3,50}$/,
    mensaje: 'De 3 a 50 letras sin tildes, números, puntos o guiones.',
  },
  // Descripciones, motivos y pedidos de armado: cualquier texto, menos < y >.
  libre: {
    permitido: /[^<>]/,
    aviso: 'Los signos < y > no se aceptan.',
    patron: /^[^<>]*$/,
    mensaje: 'El texto tiene caracteres que no se aceptan (< o >).',
  },
};

// ---------------------------------------------------------------- mensajes debajo de cada campo

/** El lugar del mensaje de un campo: un <small> después del campo, dentro de su <label>. */
function lugarDelMensaje(campo) {
  const contenedor = campo.closest('.campo') ?? campo.parentElement;
  let lugar = contenedor.querySelector(':scope > .mensaje-campo');
  if (!lugar) {
    lugar = document.createElement('small');
    lugar.className = 'mensaje-campo';
    lugar.setAttribute('aria-live', 'polite');
    contenedor.append(lugar);
  }
  return lugar;
}

/** Marca el campo con un error (en rojo) o lo limpia (texto vacío). */
export function marcarCampo(campo, texto) {
  const lugar = lugarDelMensaje(campo);
  lugar.textContent = texto ?? '';
  lugar.classList.remove('aviso-campo');
  lugar.hidden = !texto;
  if (texto) {
    campo.setAttribute('aria-invalid', 'true');
    campo.closest('.campo')?.classList.add('invalido');
  } else {
    campo.removeAttribute('aria-invalid');
    campo.closest('.campo')?.classList.remove('invalido');
  }
}

/**
 * Un aviso para cuando se borra una letra que no va. Queda hasta que se sale del campo: si se
 * fuera solo, la pantalla se movería en cualquier momento, quizás justo cuando se toca un botón.
 */
function avisarEnCampo(campo, texto) {
  const lugar = lugarDelMensaje(campo);
  if (campo.getAttribute('aria-invalid') === 'true') return; // ya hay un error a la vista
  lugar.textContent = texto;
  lugar.classList.add('aviso-campo');
  lugar.hidden = false;
}

// Mientras se aprieta el mouse (o el dedo) no se agregan ni se sacan mensajes: si se sale de un
// campo tocando «Guardar», el mensaje que aparece o se va correría el botón entre que se aprieta y
// se suelta, y el clic no le llegaría. El control se hace apenas termina el clic.
let apretando = false;
document.addEventListener('pointerdown', () => (apretando = true), true);
document.addEventListener('pointerup', () => setTimeout(() => (apretando = false)), true);
document.addEventListener('pointercancel', () => (apretando = false), true);

/** Corre `controlar` ahora, o después del clic si se está apretando. */
function despuesDelClic(controlar) {
  if (!apretando) return controlar();
  const despues = () => {
    document.removeEventListener('pointerup', despues, true);
    document.removeEventListener('pointercancel', despues, true);
    setTimeout(controlar); // el clic se despacha justo después de soltar
  };
  document.addEventListener('pointerup', despues, true);
  document.addEventListener('pointercancel', despues, true);
}

// ---------------------------------------------------------------- reglas de un campo

/** El nombre del campo como lo ve el usuario: el texto de su etiqueta. */
const etiquetaDe = (campo) => campo.dataset.nombre ?? campo.closest('label')?.querySelector('span')?.textContent?.trim() ?? 'este dato';

/** Devuelve el mensaje de error del campo, o '' si está bien. */
export function errorDe(campo) {
  if (campo.disabled || campo.closest('[hidden]')) return '';
  const valor = campo.type === 'checkbox' ? campo.checked : campo.value.trim();
  if (campo.required && (valor === '' || valor === false)) return campo.dataset.requerido ?? `Completá «${etiquetaDe(campo)}».`;
  if (valor === '' || campo.type === 'checkbox') return '';

  const regla = REGLAS[campo.dataset.validar];
  if (regla && !regla.patron.test(valor)) return campo.dataset.mensaje ?? regla.mensaje;

  if (campo.dataset.validar === 'entero') {
    const numero = Number(valor);
    const min = campo.dataset.min !== undefined ? Number(campo.dataset.min) : null;
    const max = campo.dataset.max !== undefined ? Number(campo.dataset.max) : null;
    if (min !== null && numero < min) return `Tiene que ser ${min} o más.`;
    if (max !== null && numero > max) return `Tiene que ser ${max.toLocaleString('es-AR')} o menos.`;
  }
  const minimo = Number(campo.getAttribute('minlength') ?? 0);
  if (minimo && valor.length < minimo) return `Tiene que tener al menos ${minimo} caracteres.`;
  if (campo.dataset.igualA) {
    const otro = campo.form?.elements[campo.dataset.igualA];
    if (otro && otro.value !== campo.value) return campo.dataset.mensajeIgual ?? 'No coincide.';
  }
  return '';
}

/** Saca de un texto los caracteres que la regla no permite. Devuelve [texto limpio, ¿sacó algo?]. */
function filtrar(texto, regla) {
  let limpio = [...texto].filter((c) => regla.permitido.test(c)).join('');
  if (regla.largo && limpio.length > regla.largo) limpio = limpio.slice(0, regla.largo);
  return [limpio, limpio !== texto];
}

// ---------------------------------------------------------------- el formulario

/**
 * Engancha la validación en vivo a todos los campos del formulario que tengan data-validar, y a
 * los obligatorios. Se puede llamar más de una vez: solo engancha una.
 */
export function validarEnVivo(form) {
  if (form.dataset.validacion) return form;
  form.dataset.validacion = 'si';

  // El teclado del celular: numérico en los campos de números.
  for (const campo of form.querySelectorAll('[data-validar]')) {
    const regla = REGLAS[campo.dataset.validar];
    if (regla?.teclado && !campo.getAttribute('inputmode')) campo.setAttribute('inputmode', regla.teclado);
    if (regla?.largo && !campo.getAttribute('maxlength')) campo.setAttribute('maxlength', String(regla.largo));
  }

  // Mientras se escribe (o se pega): se saca lo que no va y se avisa.
  form.addEventListener('input', (e) => {
    const campo = e.target;
    const regla = REGLAS[campo.dataset?.validar];
    if (regla && typeof campo.value === 'string') {
      const [limpio, saco] = filtrar(campo.value, regla);
      if (saco) {
        const posicion = Math.max(0, (campo.selectionStart ?? limpio.length) - (campo.value.length - limpio.length));
        campo.value = limpio;
        campo.setSelectionRange?.(posicion, posicion);
        avisarEnCampo(campo, regla.aviso);
      }
    }
    // Si tenía un error y ahora está bien, el error se va en el momento.
    if (campo.getAttribute?.('aria-invalid') === 'true' && !errorDe(campo)) marcarCampo(campo, '');
  });

  // Al salir del campo: se controla el dato completo (si se sale con un clic, después del clic).
  form.addEventListener('focusout', (e) => {
    const campo = e.target;
    if (!campo.matches?.('input, select, textarea') || campo.type === 'checkbox') return;
    if (campo.value === '' && !campo.dataset.tocado) {
      // Todavía no lo completó: no se lo reta, pero se saca el aviso si había uno.
      if (campo.getAttribute('aria-invalid') !== 'true') despuesDelClic(() => campo.isConnected && marcarCampo(campo, ''));
      return;
    }
    campo.dataset.tocado = 'si';
    despuesDelClic(() => campo.isConnected && marcarCampo(campo, errorDe(campo)));
  });
  return form;
}

/**
 * Controla todo el formulario antes de mandarlo. Marca cada campo con su error, lleva el foco al
 * primero y devuelve false si hay alguno.
 */
export function formularioValido(form) {
  validarEnVivo(form);
  let primero = null;
  for (const campo of form.querySelectorAll('input, select, textarea')) {
    if (!campo.name || campo.type === 'hidden') continue;
    const error = errorDe(campo);
    marcarCampo(campo, error);
    if (error && !primero) primero = campo;
  }
  primero?.focus();
  return primero === null;
}

/**
 * Los errores de datos que devuelve la API (400) van al lado de cada campo. La API los manda con
 * el nombre del campo como en el JSON: "dni", "domicilio.calle", "detalles[0].monto".
 * Devuelve los que no encontró en el formulario, para mostrarlos en el recuadro de errores.
 */
export function marcarErroresDeLaApi(form, error) {
  if (!error?.campos) return null;
  const sinCampo = {};
  for (const [clave, mensajes] of Object.entries(error.campos)) {
    const partes = clave.split('.');
    const ultimo = partes[partes.length - 1].replace(/\[\d+\]$/, '');
    const nombre = ultimo.charAt(0).toLowerCase() + ultimo.slice(1);
    const indice = /\[(\d+)\]/.exec(clave)?.[1];
    const candidatos = [...form.querySelectorAll(`[name="${CSS.escape(nombre)}"]`)];
    const campo = indice !== undefined && candidatos.length > Number(indice) ? candidatos[Number(indice)] : candidatos[0];
    if (campo) marcarCampo(campo, [mensajes].flat().join(' '));
    else sinCampo[clave] = mensajes;
  }
  form.querySelector('[aria-invalid="true"]')?.focus();
  return sinCampo;
}
