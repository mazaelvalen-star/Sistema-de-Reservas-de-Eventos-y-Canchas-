# Pantallas del sistema de reservas

Las pantallas que usa la administración del complejo. Son una aplicación aparte de la API: le piden
los datos por HTTP y mandan el token del login en cada pedido (RN25). Están hechas con JavaScript,
HTML y CSS, sin frameworks, y [Vite](https://vite.dev) las sirve mientras se programa.

## Cómo levantarlas

Necesitás [Node.js](https://nodejs.org) 18 o más nuevo, y la API corriendo (ver
[`src/README.md`](../src/README.md)).

1. **Levantá la API.** En una terminal, desde la raíz del repositorio:

   ```bash
   dotnet run --project src/AtepReservas.Api
   ```

   Tiene que quedar escuchando en `http://localhost:5080`.

2. **Instalá las dependencias de las pantallas.** En otra terminal, la primera vez:

   ```bash
   cd frontend
   npm install
   ```

   Baja Vite y las tipografías. Se hace una sola vez; después ya no hace falta internet.

3. **Levantá las pantallas:**

   ```bash
   npm run dev
   ```

   Abrí `http://localhost:5173` y entrá con `admin` / `Admin.2026` (Administrador) o con
   `administrativo` / `Atep.2026` (Administrativo).

> **Por qué no hace falta configurar CORS.** Vite recibe los pedidos a `/api/...` y se los pasa a la
> API (es un *proxy*, configurado en `vite.config.js`). Para el navegador, las pantallas y la API
> están en el mismo lugar. Si la API corre en otro puerto: `API_URL=http://localhost:5000 npm run dev`
> (en PowerShell: `$env:API_URL="http://localhost:5000"; npm run dev`).

Si la pantalla dice «No se pudo conectar con la API», la API no está corriendo. Si dice que la
sesión venció, volvé a iniciar sesión: el token dura 8 horas, y también vence si se reinicia la API
sin `Jwt:Clave` configurada.

## Qué pantallas hay

| Pantalla | Qué hace | Requisitos |
| --- | --- | --- |
| Iniciar sesión | Usuario y clave. Guarda el token y los permisos del usuario. | RF20 |
| Inicio | Las reservas de hoy, las de los próximos 7 días y las que esperan la seña, con su vencimiento. | RF11, RF15 |
| Agenda | Una fila por espacio y una columna por día, desde hoy. Tocar un hueco abre una reserva nueva para ese espacio y ese día. | RF02, RF09, RF11 |
| Reservas | Lista con filtros por fecha, estado y espacio. | RF11 |
| Nueva reserva | Cliente, horario y espacios; o «Evento oficial del gremio», sin cliente y sin cargo (RN24). Muestra qué está libre en ese horario y el precio estimado según la condición del cliente. Si choca con otra reserva, ofrece los espacios libres del mismo tipo. | RF02, RF09, RF10, RN01, RN07, RN15, RN24 |
| Detalle de una reserva | Datos, cuenta (total, seña, pagado, saldo) y pagos. Registrar un pago, con uno o varios medios; modificar; cancelar. Si ya pagó algo, antes de cancelar ofrece pasarla a otra fecha, porque lo pagado no se devuelve (RN09). | RF12 a RF14, RF16 a RF18 |
| Disponibilidad | Qué espacios están libres y cuáles ocupados en un horario, con el botón para reservar. | RF02 |
| Clientes | Búsqueda, alta, modificación y baja. Cada cliente muestra sus reservas. | RF03 a RF06 |
| Turnos fijos | Lista, alta y baja. Cada turno lleva a sus semanas. | RF23 |
| Tarifas | El precio vigente de cada espacio y su historial. Cambiar o quitar un precio. | RF07, RF08, RF24 |
| Espacios y medios de pago | Alta, modificación y baja. Cada espacio tiene su seña mínima; las canchas no llevan (RN15, RN20). | RF01, RF19 |
| Usuarios | Usuarios, empleados y perfiles con sus permisos. Solo con el permiso de usuarios. | RF21, RF25, RF26 |
| Mi cuenta | Quién inició sesión, qué puede hacer y el cambio de la propia clave. | RF20 |

Cada pantalla muestra solo los botones que el perfil puede usar (RN19). Igual, la que decide es la
API: si alguien manda el pedido a mano, responde 403.

## Cómo está armado

```
frontend/
├── index.html          la página: solo carga src/main.js
├── vite.config.js      el puerto 5173 y el proxy a la API
└── src/
    ├── main.js         el menú y qué pantalla mostrar según la dirección (#/reservas/12)
    ├── api.js          todos los pedidos a la API: agrega el token y convierte los errores
    ├── sesion.js       el token, el usuario y sus permisos (localStorage)
    ├── html.js         html`...`: arma HTML escapando los datos
    ├── ui.js           ventanas, avisos, errores y formularios
    ├── componentes.js  piezas repetidas: buscador de clientes, horario, domicilio
    ├── formato.js      fechas, horas y plata en formato argentino
    ├── estilos.css     colores, tipografías y el diseño de todas las pantallas
    └── paginas/        una pantalla por archivo
```

Cada pantalla es una función que recibe el lugar donde dibujarse, pide los datos y engancha los
botones:

```js
export default async function clientes(lugar) {
  const lista = await get('/clientes');                       // 1. pide los datos a la API
  lugar.innerHTML = String(html`<ul>${lista.map((c) =>        // 2. arma el HTML
    html`<li>${c.apellido}, ${c.nombre}</li>`)}</ul>`);
  lugar.querySelector('ul').addEventListener('click', ...);   // 3. engancha los eventos
}
```

**Por qué `html```:** todo lo que viene de los datos se escapa. Si un cliente se llama
`<script>alert(1)</script>`, se ve ese texto y no se ejecuta nada.

**Las fechas** viajan sin zona horaria, como las guarda la API: `2026-12-05T21:00:00` es la hora del
complejo. `formato.js` las arma y las lee a mano para no pasar por UTC.

**Horarios que cruzan la medianoche:** si la hora de fin es menor que la de inicio, la reserva
termina al día siguiente. Así se carga un evento de 21:00 a 04:00.

## Para la presentación

Un recorrido corto que muestra las reglas principales:

1. Entrar como `admin` y mostrar el inicio y la agenda.
2. **Nueva reserva** del Quincho 1 para un cliente no afiliado: el precio sale de su tarifa y pide
   seña (RN07, RN15). Queda «Pendiente de seña».
3. En el detalle, **registrar la seña** con dos medios (efectivo y transferencia): queda confirmada.
4. Otra **nueva reserva** en el mismo quincho y horario: la API la rechaza (RN01) y ofrece el
   Quincho 2, que está libre. Usarlo y registrarla.
5. **Cancelar** la reserva del paso 3: como ya pagó la seña, el sistema avisa que no se devuelve y
   ofrece **pasarla a otra fecha** (RN09). Pasarla a la semana siguiente: sigue confirmada.
6. **Nueva reserva** marcando «Evento oficial del gremio»: no pide cliente, no se cobra y queda
   confirmada (RN24).
7. **Espacios**: cada uno con su seña mínima (RN15); las canchas no llevan (RN20).
8. **Tarifas**: cambiar un precio y abrir el historial (RN27).
9. Salir y entrar como `administrativo`: no ve Usuarios ni puede cambiar precios (RN12, RN19).
