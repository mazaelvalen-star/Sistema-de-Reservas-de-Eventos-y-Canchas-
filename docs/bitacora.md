# Bitácora de sprints

Una entrada por etapa: qué se buscaba, qué quedó hecho, qué se decidió y qué falta. Se actualiza al
cerrar cada sprint, que es cuando se une su rama a `main`.

## Planificación y relevamiento · octubre de 2026

**Objetivo.** Entender cómo trabaja hoy el complejo y definir el modelo de datos.

**Hecho**

- Entrevista con la administración del complejo, el 16/10/2026.
- Reglas de negocio: 14 para presentar, 6 de ellas confirmadas en la entrevista.
- Diagrama entidad-relación, hasta la versión 4, del 02/11/2026.
- Avance en PDF enviado a la docente el 02/11/2026: problema, reglas de negocio y DER.

**Decisiones**

- Las canchas entran en el sistema, junto con el salón, los quinchos y la cantina.
- La base sigue el DER v4 del grupo. El modelo de referencia que envió la docente el 03/11/2026 se
  usó como material de revisión.

**Quedó pendiente.** Validar con el complejo 8 reglas y 5 dudas del relevamiento.

## Sprint 1 · del 06/11 al 11/11/2026

**Objetivo.** Tener la base de datos y una API que registre reservas sin superponerlas.

**Hecho** (pull request #1, Matías Amarilla)

- Base de datos: las 13 tablas del DER v4, con sus restricciones y datos iniciales de prueba.
- API de espacios, reservas y pagos (RF01, RF02 y RF09 a RF18).

**Decisiones**

- La base se crea con un script SQL escrito a mano, y Entity Framework solo la usa.
- Las reservas no se borran: se cancelan (RN10).
- Para que dos reservas simultáneas no se superpongan, cada operación bloquea los espacios que usa.

## Sprint 2 · desde el 11/11/2026

**Objetivo.** Completar la API con todo lo que el README promete como sistema funcional, y dejarla
probada y documentada.

**Hecho** (Matías Amarilla)

- API de clientes con su domicilio, tarifas y medios de pago (RF03 a RF08 y RF19).
- Pruebas automáticas: 87 casos por HTTP, más un script que prueba 20 restricciones de la base.
- Documentación: requisitos, diccionario de datos, supuestos y esta bitácora.

**Decisiones**

- Como todavía no se pudo validar con el complejo, se sigue construyendo sobre los supuestos, que
  quedan registrados en [supuestos.md](supuestos.md) y marcados en el código con la palabra `SUPUESTO`.
- Una tarea se da por terminada cuando tiene código, casos de prueba y documentación.

**Errores encontrados y corregidos.** Los tres estaban en el código del Sprint 1 y salieron al
correr las pruebas nuevas:

- Con varios pagos simultáneos de la misma reserva, alguno podía terminar en un error de la base
  (*deadlock*). Los datos nunca quedaron mal, pero la respuesta no era la esperada. La causa era la
  actualización que marca las reservas vencidas; ahora primero consulta si hay alguna, y solo
  entonces actualiza.
- Los errores de MySQL que llegaban envueltos en otra excepción se respondían como error inesperado
  (500). Ahora se reconocen y se responde 409.
- El registro de un pago mostraba una advertencia de Entity Framework en la consola. Ahora lo pagado
  se calcula con una suma en la base.

**Quedó pendiente**

- Login con perfiles y permisos (RF20 a RF22), y la API de empleados.
- Reemplazar los datos de prueba por los datos reales del complejo.
- Cerrar el alcance: pantallas y WhatsApp (A1 y A2 en supuestos.md).
- Validar los supuestos con el complejo.

## Cambio de alcance · del 20/11 al 23/11/2026

**Objetivo.** Ajustar el sistema a lo que confirmó el complejo: no hay sitio web, y el sistema lo usa
una sola persona de la administración, en una computadora.

**Hecho** (Matías Amarilla)

- La confirmación llegó el 20/11/2026 por Emiliano Lopez, que trabaja en el complejo.
- DER v5: se quitan USUARIO, PERFIL, PERMISO y EMPLEADO. La base pasa de 13 a 9 tablas.
- API: se quitan los modelos y la configuración de usuarios, perfiles, permisos y empleados. Ningún
  pedido de la API cambió: RF01 a RF19 siguen igual.
- Pruebas de la base: se quitan R06, R07, R08 y R19, que probaban perfiles, permisos y usuarios.
  Quedan 16 casos.
- Documentación: supuestos, requisitos, diccionario de datos y los README.

**Decisiones**

- Se descartan RF20 a RF22, RN18, RN19 y S7. RN12 sigue valiendo en el complejo (el jefe define los
  precios), pero el sistema ya no la controla.
- Sin login en esta versión (A3): lo usa una sola persona y la Guía N.º 1 de Programación IV no pide
  autenticación en esta etapa. Va en un commit aparte, para poder revertirlo si otra materia lo pide.
- Si se hacen pantallas (A1), son para la administración en esa computadora, no un sitio web.

**Quedó pendiente**

- Las respuestas de Emiliano a las preguntas de supuestos.md, sobre todo las de los turnos de las
  canchas y los precios (S2, S3 y S5), que pueden cambiar tablas.
- Reemplazar los datos de prueba por los reales del complejo.
- Cerrar el alcance: pantallas y WhatsApp (A1 y A2).

## Respuestas del complejo · 23/11/2026

**Objetivo.** Aplicar lo que respondió Emiliano Lopez a las preguntas de `supuestos.md`.

**Hecho** (Matías Amarilla)

- Las canchas se cobran por hora y no llevan seña: una reserva solo de canchas queda confirmada al
  registrarla (RN07, RN20).
- Sin seña no se reserva la fecha: una reserva pendiente ya no ocupa el espacio, y el pago que completa
  la seña vuelve a controlar que el horario siga libre (RN06).
- El ingreso para decorar ocupa el espacio desde esa hora (RN17).
- El precio de una reserva sigue la tarifa vigente hasta que se paga del todo: al cambiar una tarifa se
  recalculan las reservas que no están pagadas (RN21).
- Al cancelar, el complejo se queda con la seña (RN09).
- La base no cambió de estructura, solo sus comentarios: el DER sigue siendo el v5, con las notas al día.
- Pruebas: 98 casos automáticos (eran 87). MAN-01 ahora prueba que una pendiente vencida ya no acepta
  pagos.
- Documentación: supuestos, requisitos, diccionario de datos, los README y el archivo `.http`.

**Decisiones**

- Se confirman S2 y S3, y se descartan RN13, S5, C2 y C4. RN09 pasa de candidata a regla.
- En la respuesta sobre el precio, «si no cancelaste» se entendió como «si no pagaste el total», que es
  lo que significa cancelar una deuda. En el sistema, cancelar sigue siendo dar de baja una reserva.
- El vencimiento de las pendientes queda solo como limpieza, a las 72 horas (C12).
- Aparecieron cinco supuestos del código, C9 a C13.

**Quedó pendiente**

- Los turnos fijos de las canchas (RN22, RF23): falta saber cómo funcionan.
- Pasar al sistema las reservas que ya tiene el complejo: falta saber si también las que ya pasaron (C5).
- Las preguntas nuevas de `supuestos.md`, la de WhatsApp incluida (A2).
- Reemplazar los datos de prueba por los reales del complejo.

## Segundas respuestas del complejo · 25/11/2026

**Objetivo.** Aplicar lo que respondió Emiliano Lopez a las preguntas nuevas de `supuestos.md`.

**Hecho** (Matías Amarilla)

- Turnos fijos de las canchas (RN22, RF23): tabla `turno_fijo` y `/api/turnos-fijos`. Cada semana es
  una reserva de cancha común: se paga cuando juegan y, si una semana no van, se cancela. Al dar de baja
  el turno se liberan las semanas que vienen.
- La seña es un mínimo, $50.000, y cada cliente decide cuánto deja (RN15). Antes era el 50 % del total.
- Las canchas se reservan por horas enteras (RN23): se descarta el cobro proporcional de C11.
- Las actividades del gremio se cargan sin cargo (RN24): columna `reserva.sin_cargo`, monto 0, sin seña
  y confirmadas. Ocupan el espacio como cualquier reserva.
- DER v6: suma TURNO_FIJO y, en RESERVA, `id_turno_fijo` y `sin_cargo`. La base pasa de 9 a 10 tablas.
- Pruebas: 118 casos automáticos (eran 98) y 20 de restricciones de la base (eran 16).
- Documentación: supuestos, requisitos, diccionario de datos, los README, el archivo `.http` y el
  relevamiento.

**Decisiones**

- Se confirman C1, C5 y C9. C11 se descarta: pasó a ser RN23.
- Las semanas de un turno fijo no se calculan en cada consulta: se crean como reservas, 52 semanas
  hacia adelante, y el sistema las va renovando solo (C16). Así se reusan la superposición, el
  calendario, los pagos y los cambios de precio.
- «Se pacta una semana antes» se entendió como la forma de acordar el turno; el sistema no exige esa
  anticipación.
- Aparecieron cuatro supuestos del código, C14 a C17.

**Quedó pendiente**

- Las preguntas nuevas de `supuestos.md`, la de WhatsApp incluida (A2).
- Cargar las reservas que vienen, que hoy están anotadas en el complejo.
- Reemplazar los datos de prueba por los reales del complejo.

## Revisión de la cátedra: vuelven los usuarios · 25/11/2026

**Objetivo.** La docente revisó el DER y pidió que el empleado que usa el sistema esté registrado y
entre con su usuario y su clave, aunque hoy sea una sola persona: puede cambiar, y hay que saber quién
hizo cada cosa. Sacar el login con el DER v5 fue un error, y nos atrasó.

**Hecho** (Matías Amarilla)

- DER v7: vuelven EMPLEADO, USUARIO, PERFIL y PERMISO, ahora con PERFIL_PERMISO (muchos a muchos), y
  RESERVA, PAGO, TURNO_FIJO y TARIFA guardan quién los registró. La base pasa de 10 a 15 tablas.
- Modelo relacional y DER en notación de Chen, como se ve en clase (`docs/modelo-relacional.md`,
  `docs/der-chen-v7.png`), además del DER pata de gallo (`docs/der-v7.png`).
- Inicio de sesión con token (RN25, RF20), permisos por perfil en cada acción que registra o cambia algo
  (RN19 y RN12, RF21), y altas y bajas de empleados, usuarios y perfiles (RF25 y RF26).
- Historial de tarifas (RN27, RF24): cambiar un precio ya no pisa el anterior.
- Pruebas: 161 casos automáticos (eran 118) y 29 de restricciones de la base (eran 20).
- Documentación: supuestos, requisitos, diccionario de datos, los README, el archivo `.http` y el
  relevamiento.

**Decisiones**

- Sesión con token JWT y no con cookie, porque las pantallas van a ser una aplicación aparte. Dura 8
  horas, un turno de trabajo. Los permisos no viajan en el token: se leen de la base en cada pedido, así
  una baja o un cambio de perfil valen en el momento (RN26).
- Los perfiles no heredan permisos entre sí: cada perfil tiene los que se le asignan (S7 sigue
  descartado). Hay dos, Administrador y Administrativo, con un reparto propuesto por el equipo (C18).
- Consultar solo pide haber iniciado sesión. Registrar, cambiar o dar de baja algo pide un permiso.
- Empleados y usuarios no se borran: se dan de baja (RN26), porque quedan anotados en lo que registraron.
- La revisión del DER v4, hecha con IA, se tomó como guía y no al pie de la letra.
- Aparecen RN25 a RN27, S8 y C18. A3 (sin login) se descarta.

**Quedó pendiente**

- Las pantallas (A1), que ahora empiezan por el login.
- Preguntarle al complejo quiénes van a usar el sistema y quién carga los precios (C18).

## Sprint 3: las pantallas · 29/11/2026

**Objetivo.** Presentar el sistema funcionando de punta a punta: hasta ahora se demostraba con Swagger
y las pruebas automáticas (A1).

**Hecho** (Matías Amarilla)

- `frontend/`: las pantallas de la administración, en JavaScript sin frameworks, con Vite. Login,
  inicio, agenda de 7 días, reservas (lista, alta, detalle, cobro, modificación y cancelación),
  disponibilidad, clientes, turnos fijos, tarifas con historial, espacios, medios de pago, usuarios y
  mi cuenta.
- Cada pantalla muestra solo lo que permite el perfil del usuario (RN19).
- La nueva reserva muestra qué espacios están libres y el precio estimado mientras se completa. Si
  el horario choca (RN01), ofrece los espacios libres del mismo tipo.
- Se probaron todas las pantallas con un navegador automático contra una copia de la API con los
  mismos datos. Falta la prueba a mano contra la API real (MAN-03).

**Decisiones**

- Sin frameworks: lo que hace cada pantalla se lee en un solo archivo, y alcanza con `npm install`.
- Vite pasa los pedidos de `/api` a la API (*proxy*): no hace falta configurar CORS para programar.
- La agenda arranca hoy y muestra 7 días, porque la administración mira lo que viene.
- El precio de la nueva reserva es un cálculo previo: el que vale es el que devuelve la API al guardar.
- A1 (sin pantallas) se descarta.

**Quedó pendiente**

- Correr MAN-03 con la API real.
- La comunicación por WhatsApp (A2).

## Últimas respuestas del complejo y primera corrida real · 29/11/2026

**Objetivo.** Aplicar las respuestas de Emiliano Lopez del 29/11/2026 y probar todo con los paquetes de
NuGet de verdad, antes de la entrega del 30/11/2026.

**Respuestas** (Emiliano Lopez, desde el complejo)

- La seña mínima no es la misma para todos los espacios: depende del valor del espacio (RN15, era C15).
- Lo pagado no se devuelve: lo único que queda es pasar la reserva a otra fecha (RN09, era C13).
- Las actividades del gremio se anotan como evento oficial (RN24, era C14).
- Si se da un turno fijo, no tiene que haber ninguna semana ya reservada (RN22, era C17).
- La atención por WhatsApp sigue en pie (A2).

**Hecho** (Matías Amarilla)

- DER v8: ESPACIO suma `senia_minima`; en RESERVA, `sin_cargo` pasa a `evento_oficial` e
  `id_cliente` puede quedar nula.
- La seña mínima de una reserva es la de sus espacios (`CalculoDeSenia`); se carga en la pantalla
  Espacios. Reemplaza a `Reglas:SeniaMinima`.
- Eventos oficiales: sin cliente, sin cargo, sin seña y con el nombre de la actividad. En la nueva
  reserva, con la casilla «Evento oficial del gremio».
- Al cancelar una reserva con pagos, la pantalla avisa que no se devuelve y ofrece «Pasar a otra fecha».
- MySqlConnector 2.6.2: la 2.4.0 que traía Pomelo tenía una vulnerabilidad conocida.
- «Mi cuenta» ya no pide los permisos cuando el perfil no puede verlos (daba un 403 en la consola).
- Se sacó `extras/` (el MER de Workbench de antes del DER v7) y git ignora los `.patch`.
- Primera corrida con los paquetes reales: 169 de 169 casos automáticos (8 nuevos), 34 de 34
  restricciones (5 nuevas) y MAN-03 con un navegador automático contra la API real.

**Decisiones**

- Cada espacio tiene un monto de seña mínima, que la administración fija según su valor. Si una
  reserva junta varios espacios con seña, se suman (C19, nuevo).
- La API ya permitía cambiar la fecha de una reserva sin tocar sus pagos, así que «pasar a otra fecha»
  es la modificación de siempre; lo nuevo es que la pantalla la ofrece antes de cancelar.
- WhatsApp: la atención sigue, pero el grupo decidió dejar el asistente del entregable 5 para una
  versión futura.

**Quedó pendiente**

- Preguntar las señas reales de cada quincho y de la cantina, y si se suman (C19).
- Unir las ramas del TP2, TP3 y TP4 (`tp2-metodologia-strategy`, `tp3-refactor-code-review` y
  `tp4-suite-pruebas`): `docs/TP2` ya enlaza el código del patrón Strategy, que solo está en ellas.

## Correcciones de la cátedra · 01/12/2026

**Objetivo.** Aplicar las correcciones que hizo la cátedra en la presentación del 01/12/2026, y cerrar
las formas de «encontrarle la vuelta» al sistema: que nadie pueda, por ejemplo, bajar el precio de un
evento, cobrarlo y volver a subirlo sin que quede registrado.

**Correcciones** (la cátedra, en la presentación)

- Validar los campos numéricos y los caracteres: un DNI o un teléfono no aceptan texto.
- Cliente: fecha de alta, usuario responsable y estado activo o inactivo, booleano.
- Domicilio: un campo enumerado (Cliente o Empleado) y el id de esa persona.
- Empleado: fecha de alta.
- Armado: mesas y sillas como un enumerado, con hasta 12 sillas por mesa. Decoración: sí o no.
- Un mensaje que diga qué pasó. El grupo lo resolvió con tres: el error al lado de cada campo, una
  confirmación antes de las acciones importantes y un aviso al terminar.
- Un historial de cambios que diga quién hizo cada cosa, y poder recuperar la clave olvidada.
- Que lo que tiene que ser booleano sea booleano.

**Hecho** (Matías Amarilla)

- DER v9, con 17 tablas: CLIENTE suma `activo`, `fecha_alta` e `id_usuario_alta`; EMPLEADO, `email` y
  `fecha_alta`; DOMICILIO dice de quién es (`tipo_titular`, `id_cliente`, `id_empleado`); RESERVA suma
  `lleva_decoracion`, `cantidad_mesas` y `sillas_por_mesa`; USUARIO, lo necesario para la clave
  temporal y el bloqueo. Tablas nuevas: `historial_cambio` y `recuperacion_clave`. El DER lógico
  está en [der-v9.png](der-v9.png).
- Validación de números y caracteres en la pantalla, en la API y en la base, con las mismas reglas
  (RNF09). La API responde los errores de datos en español, uno por campo.
- Historial de cambios (RN31): la API anota sola cada alta, cambio y baja, en la misma transacción que
  el cambio, con el usuario, la hora, los valores de antes y de después y el motivo. Se ve en el
  detalle de cada reserva, en la ficha de cada cliente y en la pantalla «Historial de cambios».
- Recuperar la clave (RN29): un código de 6 números por email, o una clave temporal del administrador
  que se cambia al entrar. Bloqueo de 15 minutos después de 5 claves incorrectas (RN30).
- Clientes con baja lógica (RN11): no se borran, y a uno dado de baja no se le registran reservas.
- Pantallas: validación mientras se escribe, confirmaciones, avisos, el armado con listas, la
  decoración como casilla, el historial, la recuperación de la clave y «Mi cuenta» con la clave
  temporal.
- Pruebas: 242 de 242 casos automáticos (73 nuevos: VAL, ARM, HIS, FRA, REC, BLO y los nuevos de
  CLI, TAR y USU), 57 de 57 restricciones de la base (R39 a R61, nuevas) y el recorrido de las
  pantallas con un navegador automático contra la API real (MAN-03).

**Vueltas que se cerraron**

- Un precio corregido el mismo día pisaba al anterior, y quitar una tarifa ese mismo día la borraba:
  no quedaba rastro. Ahora cada cambio es una fila con fecha y hora, y nada se borra (RN27).
- Cualquiera que podía reservar podía anotar un evento oficial, que no se cobra. Ahora pide el permiso
  `EVENTOS_OFICIALES` (RN33).
- Una cancha pagada por una hora se podía alargar a tres sin pagar la diferencia (RN34).
- Una reserva que ya se jugó se podía pasar a otra fecha y volver a usar lo pagado (RN35).
- Un mismo ticket servía para dos pagos, y un pago se podía cambiar o borrar escribiendo en MySQL
  (RN32: `UNIQUE` y triggers).
- Se podía probar claves sin límite (RN30).
- Con dos pedidos de código seguidos para el mismo usuario, la base rechazaba el segundo y la respuesta
  distinta delataba que el usuario existía. Apareció al probar a mano y se corrigió (REC-10 a REC-12).
- En las pantallas, si un campo mostraba un aviso y se tocaba enseguida «Guardar», el aviso se iba, el
  botón se corría y el clic no llegaba. Ahora los mensajes de un campo se acomodan después del clic.

**Decisiones**

- Las mismas reglas en los tres lugares: la pantalla ayuda a escribir bien, la API explica qué está
  mal y la base es la última barrera, por si alguien carga datos sin pasar por la API.
- El historial lo escribe el `DbContext` al guardar, no cada service: así no hay forma de olvidarse de
  anotar un cambio. La base no deja modificarlo ni borrarlo (triggers).
- El detalle de cada cambio se guarda en JSON (la explicación está en el
  [modelo relacional](modelo-relacional.md#normalización)).
- Sin un servidor de correo configurado, la API deja cada correo como archivo en
  `src/AtepReservas.Api/correos-de-prueba`, para poder probar la recuperación en la PC de desarrollo.
- RN32 a RN35 son decisiones del grupo para cerrar esas vueltas: quedan en
  [supuestos.md](supuestos.md#reglas-de-negocio-pendientes) para confirmarlas con el complejo. Aparece
  C20 (hasta 50 mesas).

**Quedó pendiente**

- Pasar el DER conceptual (Chen) a la v9: el lógico ya está actualizado.
- Preguntarle al complejo C20 y RN32 a RN35.
- Configurar el servidor de correo del complejo para la recuperación de la clave (`Correo` en
  `appsettings.json` y la clave con `dotnet user-secrets`).
- Unir las ramas del TP2, TP3, TP4 y TP5.

## Documentos de la versión corregida · 08/12/2026

**Objetivo.** Llevar las correcciones del 01/12/2026 a los documentos de la entrega: la Carpeta del TFI,
el Anexo, el Manual de usuario y el Relevamiento.

**Hecho** (Matías Amarilla)

- DER conceptual v9, en notación de Chen: los atributos nuevos de CLIENTE, EMPLEADO, USUARIO, RESERVA y
  DOMICILIO, y RECUPERACION_CLAVE e HISTORIAL_CAMBIO con sus relaciones. Lo nuevo lleva la marca `v9`,
  como en el de pata de gallo ([der-chen-v9.png](der-chen-v9.png) y
  [der-chen-v9.drawio](der-chen-v9.drawio)).
- Manual de usuario 1.1: cómo avisa el sistema, recuperar la clave, la clave temporal y el bloqueo, el
  historial de cambios, la baja de clientes, el armado y la decoración, con 32 capturas nuevas en
  [manual](manual).
- Carpeta del TFI: la arquitectura con el historial y el correo, y el diagrama de Gantt hasta el
  08/12/2026, en [carpeta](carpeta).
- El mensaje de usuario bloqueado nombraba el enlace como «¿Olvidaste tu clave?»; ahora dice «¿Te
  olvidaste la clave?», igual que la pantalla de inicio de sesión.

**Quedó pendiente**

- Preguntarle al complejo C20 y RN32 a RN35.
- Configurar el servidor de correo del complejo para la recuperación de la clave.
- Unir las ramas del TP2, TP3, TP4 y TP5.

## Los sí/no, booleanos de verdad · 09/12/2026

**Objetivo.** Que lo booleano sea booleano también en la base, como pidió la cátedra el 01/12/2026.

**Lo que se encontró**

- Las 10 columnas de sí/no ya estaban declaradas `BOOLEAN`, pero Workbench muestra `tinyint(1)`: MySQL
  no tiene un tipo booleano propio, y `BOOLEAN` es otro nombre de `TINYINT(1)`.
- Por eso la base aceptaba cualquier número de -128 a 127 en un sí/no: un cliente con `activo` = 7 se
  guardaba sin error. Solo `lleva_decoracion` y `evento_oficial` estaban cubiertas, de rebote, por las
  reglas de RN17 y RN24.
- `tarifa.vigente`, la columna calculada, era el único sí/no que seguía escrito como `TINYINT`.

**Hecho** (Matías Amarilla)

- Cada sí/no lleva un `CHECK` que solo deja 0 (FALSE) o 1 (TRUE), con nombre `ck_<tabla>_<columna>_bool`.
- `tarifa.vigente` pasó a `BOOLEAN`: vale TRUE o NULL, y el `UNIQUE` de la tarifa vigente sigue igual.
- Pruebas: R62 a R71 en `tests/restricciones.sql`, 67 de 67. Con el esquema anterior, 8 de los 10
  casos nuevos daban «FALLA: la base lo aceptó».
- Diccionario de datos actualizado.

**Decisiones**

- Se quedó `BOOLEAN` con `CHECK`, y no `BIT(1)`: con `BIT(1)` Workbench mostraría `bit(1)`, pero habría
  que cambiar cómo la API lee cada sí/no y en la consola los valores se ven como `0x01`. Con el `CHECK`, la
  API no cambia y la base solo acepta verdadero o falso.
- `intentos_fallidos`, `intentos`, `cantidad_mesas` y `sillas_por_mesa` siguen `TINYINT UNSIGNED`:
  son cantidades, no sí/no.
