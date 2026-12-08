# Requisitos del sistema

Cada requisito indica las reglas de negocio que aplica, dónde está en la API y qué casos de prueba lo
verifican. Así se puede seguir el camino completo: lo que pidió el complejo, la regla, el código y la
prueba.

- Las **reglas** (RN01, RN02...) están en el documento de relevamiento, con su fuente y su estado.
  Las que siguen sin confirmar están en [supuestos.md](supuestos.md).
- Los **casos de prueba** (ESP-01, CLI-04...) están en [`tests/`](../tests/README.md).

## Requisitos funcionales

| ID | El sistema permite | Reglas | Dónde | Pruebas | Estado |
| --- | --- | --- | --- | --- | --- |
| RF01 | Administrar los espacios: registrarlos, consultarlos, modificarlos y darlos de baja. Cada espacio tiene su seña mínima, salvo las canchas. | RN15, RN20 | `/api/espacios` | ESP-01 a ESP-14, RES-16 | Hecho, Sprint 1 (seña mínima: 29/11/2026) |
| RF02 | Consultar qué espacios están libres en un horario. | RN01, RN06, RN17, RN22 | `GET /api/espacios/disponibles` | ESP-03, RES-03, RES-07, RES-17, TUR-03, TUR-11 | Hecho, Sprint 1 |
| RF03 | Registrar clientes con su domicilio y su condición de afiliado. Queda la fecha de alta y el usuario responsable del alta, y el cliente nace activo. | RN08, RN25 | `POST /api/clientes` | CLI-04 a CLI-08, VAL-01 a VAL-09 | Hecho, Sprint 2; alta y responsable: 01/12/2026 |
| RF04 | Consultar los clientes y buscarlos por DNI o por nombre, solo los activos o también los dados de baja. | RN11 | `GET /api/clientes` (`?activos=true`) | CLI-01 a CLI-03, CLI-14 | Hecho, Sprint 2 |
| RF05 | Modificar los datos de un cliente y de su domicilio. | RN08 | `PUT /api/clientes/{id}` | CLI-09, CLI-10 | Hecho, Sprint 2 |
| RF06 | Dar de baja un cliente que no tiene reservas por delante, sin borrarlo: sus reservas y pagos siguen a su nombre. A un cliente dado de baja no se le registran reservas ni turnos fijos, y se lo puede volver a dar de alta. | RN11 | `DELETE /api/clientes/{id}` (baja lógica) y `PUT /api/clientes/{id}` con `activo` | CLI-11 a CLI-18, R60, R61 | Hecho, Sprint 2; baja lógica: 01/12/2026 |
| RF07 | Consultar la lista de precios vigentes. | — | `GET /api/tarifas` y `GET /api/espacios/{id}/tarifas` | TAR-01 a TAR-03, TAR-20, SES-08 | Hecho, Sprint 2 |
| RF08 | Definir, cambiar y quitar la tarifa de un espacio para afiliados y para no afiliados, con un motivo opcional. El precio anterior queda en el historial con la fecha y la hora en que dejó de valer: ninguno se pisa ni se borra, aunque cambie dos veces el mismo día. Al cambiarla, se actualizan las reservas que no están pagadas del todo, y el cambio queda en el historial de cada una. | RN07, RN12, RN21, RN27, RN31 | `PUT` y `DELETE /api/espacios/{id}/tarifas/{condicion}` | TAR-04, TAR-06 a TAR-10, TAR-12 a TAR-17, TAR-19, TAR-21, TAR-22, SES-09, USU-12, USU-14 | Hecho, Sprint 2; historial, Sprint 3; con hora y motivo: 01/12/2026 |
| RF09 | Registrar una reserva de uno o varios espacios para un cliente activo, con el armado (cantidad de mesas y sillas por mesa, elegidas de listas) y si ingresan antes a decorar. Las actividades del gremio se registran como evento oficial: sin cliente y sin cargo, y solo con el permiso de eventos oficiales. | RN01, RN03, RN05, RN06, RN07, RN08, RN11, RN15, RN16, RN17, RN20, RN23, RN24, RN28, RN33 | `POST /api/reservas` | RES-01 a RES-16, RES-26, RES-28 a RES-33, ARM-01 a ARM-06, CLI-15, FRA-01 | Hecho, Sprint 1; armado y decoración: 01/12/2026 |
| RF10 | Rechazar una reserva superpuesta y proponer espacios libres del mismo tipo. | RN01, RN06 | Respuesta 409 de `POST /api/reservas`, de `PUT /api/reservas/{id}` y del pago que completa la seña | RES-05, RES-22, RES-29, PAG-12, TUR-04, SIM-01 | Hecho, Sprint 1 |
| RF11 | Consultar el calendario de reservas, con filtros por fecha, espacio, cliente, estado y turno fijo. | — | `GET /api/reservas` | RES-18 a RES-20, TUR-02 | Hecho, Sprint 1 |
| RF12 | Consultar una reserva con sus espacios, sus pagos, la seña mínima que le corresponde y el saldo. | RN15, RN20, RN24 | `GET /api/reservas/{id}` | RES-25, CAN-02, TAR-06, TAR-07, TUR-12 | Hecho, Sprint 1 |
| RF13 | Modificar el horario y los datos del evento de una reserva, o pasarla a otra fecha sin perder lo pagado. Si no está pagada del todo, el monto se recalcula; si ya está pagada y se agregan horas de cancha, las horas de más se cobran. Una reserva que ya empezó no se modifica. | RN01, RN03, RN07, RN09, RN17, RN21, RN23, RN34, RN35 | `PUT /api/reservas/{id}` | RES-21 a RES-24, RES-27, CAN-04, ARM-07, FRA-04 a FRA-09 | Hecho, Sprint 1; RN34 y RN35: 01/12/2026 |
| RF14 | Cancelar una reserva sin eliminarla, con un motivo opcional que queda en el historial. Quien cancela pierde lo pagado; si ya pagó algo, la pantalla ofrece primero pasarla a otra fecha. | RN09, RN10, RN31 | `DELETE /api/reservas/{id}?motivo=` | CAN-01 a CAN-08, TUR-08, HIS-04, HIS-05 | Hecho, Sprint 1 |
| RF15 | Vencer las reservas pendientes que no registran la seña a tiempo. Como no ocupan la fecha, no liberan nada: es para que no se acumulen. | RN06, C12 | Automático, antes de cada operación | MAN-01 | Hecho, Sprint 1 |
| RF16 | Registrar un pago con uno o varios medios de pago. Un número de ticket no se usa dos veces, y un pago registrado no se puede modificar ni borrar. | RN05, RN15, RN32 | `POST /api/reservas/{id}/pagos` | PAG-01 a PAG-13, CAN-05, CAN-08, MED-06, MED-08, TUR-09, FRA-02, FRA-03, R52 a R56 | Hecho, Sprint 1; RN32: 01/12/2026 |
| RF17 | Confirmar la reserva cuando lo pagado alcanza la seña mínima, si el horario sigue libre. | RN01, RN05, RN06, RN15 | El mismo pedido de RF16 | PAG-01, PAG-02, PAG-11 a PAG-13, CAN-08 | Hecho, Sprint 1 |
| RF18 | Consultar los pagos de una reserva. | — | `GET /api/reservas/{id}/pagos` | PAG-06 | Hecho, Sprint 1 |
| RF19 | Administrar los medios de pago. | — | `/api/tipos-pago` | MED-01 a MED-08 | Hecho, Sprint 2 |
| RF20 | Iniciar sesión con usuario y clave, consultar quién inició sesión y cambiar la propia clave. Todo lo demás pide haber iniciado sesión. | RN25, RN26 | `POST /api/auth/login`, `GET /api/auth/yo` y `PUT /api/auth/clave` | SES-01 a SES-07, USU-10, USU-19, USU-20, USU-26 a USU-28 | Hecho, Sprint 3 |
| RF21 | Permitir cada acción que registra o cambia algo solo a los perfiles que tienen el permiso, y repartir los permisos entre los perfiles. | RN12, RN19, RN33, C18 | Cada controller pide su permiso; `/api/perfiles` y `/api/permisos` | SES-08 a SES-10, USU-02, USU-03, USU-12 a USU-16, FRA-01, HIS-08 | Hecho, Sprint 3 |
| RF23 | Registrar los turnos fijos semanales de las canchas, consultarlos y darlos de baja. Cada semana es una reserva que se paga cuando juegan. | RN07, RN20, RN22, RN23 | `/api/turnos-fijos` | TUR-01 a TUR-16 | Hecho, Sprint 2 |
| RF24 | Consultar el historial de precios de un espacio: cuánto valió y desde cuándo hasta cuándo. | RN27 | `GET /api/espacios/{id}/tarifas/historial` | TAR-05, TAR-11, TAR-18 | Hecho, Sprint 3 |
| RF25 | Administrar los empleados: registrarlos con su domicilio, su email y su fecha de alta, consultarlos, modificarlos y darlos de baja. | RN26, S6 | `/api/empleados` | USU-04, USU-05, USU-23 a USU-25, VAL-15 | Hecho, Sprint 3 |
| RF26 | Administrar los usuarios: darle un usuario a un empleado, con un perfil; cambiarle el perfil, ponerle una clave temporal (que tiene que cambiar al entrar) y darlo de baja o de alta. Nadie se pone una clave temporal a sí mismo. | RN25, RN26, RN29, S8 | `/api/usuarios` | USU-01, USU-06 a USU-10, USU-17, USU-18, USU-21, USU-22, USU-29 a USU-31, BLO-08 a BLO-10 | Hecho, Sprint 3; clave temporal: 01/12/2026 |
| RF27 | Registrar quién cargó cada reserva, cada pago, cada turno fijo, cada precio y cada cliente. | RN25 | Campos `registradaPor` y `registradoPor` de las respuestas | RES-01, PAG-06, TUR-01, TAR-04, USU-11, USU-14, USU-21, CLI-04 | Hecho, Sprint 3 |
| RF28 | Recuperar la clave olvidada: se pide un código desde la pantalla de inicio de sesión y llega al email del empleado; con el código se pone una clave nueva. Si no tiene email, el administrador le pone una clave temporal. | RN29 | `POST /api/auth/recuperar` y `POST /api/auth/recuperar/confirmar`; `PUT /api/usuarios/{id}/clave` | REC-01 a REC-12, USU-10, USU-29 a USU-31, R59 | Hecho, 01/12/2026 |
| RF29 | Bloquear el usuario por 15 minutos después de 5 claves incorrectas seguidas. | RN30 | `POST /api/auth/login` | BLO-01 a BLO-07 | Hecho, 01/12/2026 |
| RF30 | Registrar en un historial cada alta, cambio y baja, con quién lo hizo, cuándo, los valores de antes y de después y el motivo, y consultarlo por reserva, por cliente y en todo el sistema. El historial no se puede modificar ni borrar. | RN31 | `GET /api/reservas/{id}/historial`, `GET /api/clientes/{id}/historial` y `GET /api/historial` (pide HISTORIAL_CONSULTAR) | HIS-01 a HIS-10, TAR-22, BLO-07, R57, R58 | Hecho, 01/12/2026 |

Las reservas de un cliente (módulo de clientes del README) se consultan con RF11:
`GET /api/reservas?idCliente=1`.

## Requisitos descartados

El 20/11/2026 el complejo confirmó que no hay sitio web y que el sistema lo usa una sola persona de la
administración, en una computadora (ver [Confirmados](supuestos.md#confirmados)). Con eso se habían
descartado también RF20 (login) y RF21 (permisos), pero el 25/11/2026 la cátedra pidió que quien usa el
sistema entre con su usuario y su clave (RN25), y los dos volvieron. Los códigos no se reutilizan.

| ID | Qué pedía | Por qué se descartó |
| --- | --- | --- |
| RF22 | Que un cliente reserve desde el sitio web y vea solo sus reservas. | No hay sitio web (RN18, descartada). |

## Requisitos no funcionales

| ID | Requisito | Cómo se cumple | Pruebas |
| --- | --- | --- | --- |
| RNF01 | Dos operaciones simultáneas no pueden dejar datos inconsistentes: ni dos reservas del mismo espacio en el mismo horario, ni pagos que superen el saldo. | Cada operación bloquea las filas que usa (`SELECT ... FOR UPDATE`) dentro de una transacción. | SIM-01 a SIM-05 |
| RNF02 | Cada error explica qué pasó. Si se debe a una regla de negocio, la respuesta trae el código de la regla. | `ManejadorDeErrores` devuelve todas las respuestas de error con el mismo formato. | Todos los casos que esperan un error |
| RNF03 | La base rechaza los datos inválidos aunque la API tenga un error, o aunque alguien escriba directo en MySQL. | Claves, `UNIQUE`, `CHECK` y triggers de `database/01_esquema.sql`. | MAN-02 (R01 a R61), SIM-06 |
| RNF04 | Las claves no se guardan en el repositorio. | La clave de MySQL y la que firma los tokens se cargan con `dotnet user-secrets`. | — |
| RNF05 | La API se puede explorar y probar desde el navegador. | Swagger, en `/swagger`, con el botón Authorize para pegar el token. | — |
| RNF06 | Las claves de los usuarios no se guardan en la base: se guarda un hash que no se puede volver atrás. | `PasswordHasher` de ASP.NET Core (PBKDF2 con sal). La respuesta nunca incluye la clave ni su hash. | USU-08 |
| RNF07 | Una sesión vale un turno de trabajo, y quien es dado de baja pierde el acceso en el momento. | El token vence a las 8 horas (`Jwt:HorasDeValidez`). En cada pedido se revisa que el usuario y su empleado sigan activos. | USU-19 |
| RNF08 | Cada requisito se puede usar desde una pantalla, en la computadora del complejo y también en un celular. Cada pantalla muestra solo lo que permite el perfil. | `frontend/`: una aplicación aparte que usa la API con el token. La tabla de pantallas está en `frontend/README.md`. | MAN-03 |
| RNF09 | Los campos numéricos (DNI, teléfono, montos, cantidades, ticket, código) no aceptan texto, y los de texto no aceptan caracteres que no van (números en un nombre, `<` o `>` en un texto libre). | En tres lugares, con las mismas reglas: la pantalla no deja escribir lo que no va (`frontend/src/validacion.js`), la API rechaza el dato con un mensaje para cada campo (`DTOs/Validaciones.cs`) y la base tiene un `CHECK` con la misma expresión regular. | VAL-01 a VAL-15, R39 a R53, MAN-03 |
| RNF10 | Cada operación avisa qué pasó: el error de cada dato va al lado de su campo, las acciones importantes (cobrar, cambiar un precio, dar de baja, poner una clave temporal, cancelar) piden confirmación, y al terminar aparece un aviso. | `frontend/src/validacion.js` y `ui.js` (`confirmar`, `confirmarConMotivo`, `avisar`). La API devuelve los errores de datos en español, con el nombre de cada campo. | MAN-03 |
| RNF11 | Nadie puede adivinar una clave probando: después de 5 intentos el usuario se bloquea, un código de recuperación admite 5 intentos y vence a los 15 minutos, y las respuestas no dicen si un usuario existe. | `AuthService` y `OpcionesSeguridad` (sección `Seguridad` de `appsettings.json`). Los códigos y las claves se guardan con hash. | BLO-01 a BLO-06, REC-03, REC-06, REC-08, REC-11, SES-03 |

## Fuera de esta versión

- Comunicación por WhatsApp (entregable 5 del README): la atención por WhatsApp sigue en pie, pero el
  grupo decidió el 29/11/2026 dejar su funcionalidad para una versión futura (A2 en
  [supuestos.md](supuestos.md#confirmados)). Mientras tanto, la atención la hace una persona y carga
  las reservas en el sistema.
- Pagos en línea, facturación electrónica y aplicación móvil: son las limitaciones que ya declara el
  README principal.
- Pasar al sistema las reservas anotadas en el complejo: son solo las que vienen (C5), y se cargan con
  RF09 y RF16, como cualquier reserva y su seña. No hace falta una función aparte.
