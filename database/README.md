# Base de datos

Scripts de MySQL 8 (8.0.16 o superior) del Sistema de Reservas del Complejo ATEP. Implementan el
**DER v9 del grupo** (01/12/2026, con las correcciones de la cátedra): 17 tablas y 8 triggers. El
modelo relacional y los diagramas están en
[`docs/modelo-relacional.md`](../docs/modelo-relacional.md).

| Archivo | Qué hace |
| --- | --- |
| `01_esquema.sql` | Borra y vuelve a crear la base `atep_reservas` con sus 17 tablas, claves, restricciones y triggers. |
| `02_datos_iniciales.sql` | Carga espacios, tarifas, medios de pago, dos clientes con domicilio, dos empleados con sus usuarios y su email, los perfiles con sus nueve permisos, una reserva de ejemplo con su seña y el historial de cambios de esa reserva. |

## Cómo correrlos

Siempre en orden, primero el 01 y después el 02:

- **MySQL Workbench:** *File → Open SQL Script*, abrir el archivo y ejecutarlo con el rayo (⚡).
- **Consola** (desde la carpeta del repositorio; funciona en PowerShell y en cmd):

  ```bash
  mysql -u root -p -e "source database/01_esquema.sql"
  mysql -u root -p -e "source database/02_datos_iniciales.sql"
  ```

  En PowerShell no sirve `mysql ... < archivo.sql`: PowerShell no acepta el `<`.

Para comprobar que quedó bien: `SELECT nombre, tipo FROM atep_reservas.espacio;` tiene que mostrar 7 espacios.

### Usuarios de prueba

| Usuario | Clave | Empleado | Perfil |
| --- | --- | --- | --- |
| `admin` | `Admin.2026` | Laura Díaz, encargada de administración (`laura.diaz@ejemplo.com`) | Administrador: puede todo, incluidos los eventos oficiales y el historial de todo el sistema. |
| `administrativo` | `Atep.2026` | Pablo Ruiz, administrativo (`pablo.ruiz@ejemplo.com`) | Administrativo: clientes, reservas, turnos fijos y pagos (C18). |

En la tabla `usuario` no están las claves sino su hash: `AQAAAAIAAYagAAAA...` es el formato del
`PasswordHasher` de ASP.NET Core (PBKDF2 con sal). Por eso no se puede crear un usuario con un `INSERT`
escribiendo la clave: se crea desde la API, con `POST /api/usuarios`, que calcula el hash. Los emails
son inventados: sirven para probar la recuperación de la clave (RN29).

> `01_esquema.sql` **borra la base entera** si ya existe. Sirve para volver a empezar de cero, pero
> no lo corran sobre datos que quieran conservar.

## Qué controla la base sola

Las restricciones frenan los datos inválidos aunque la API tenga un error. Varias traducen los
supuestos del DER:

| Restricción | Qué impide |
| --- | --- |
| `uq_cliente_dni`, `uq_espacio_nombre`, `uq_tipo_pago_nombre` | Repetir un DNI o un nombre. Sin distinguir tildes: "Salon" choca con "Salón". |
| `ck_cliente_dni`, `ck_cliente_telefono`, `ck_cliente_nombre`, `ck_cliente_email`, `ck_cliente_nro_afiliado` y los mismos de `empleado` (RNF09) | Un DNI o un teléfono con letras, un nombre con números o un email sin arroba. |
| `ck_domicilio_titular` y los `UNIQUE` de `domicilio` (S6) | Un domicilio que no dice de quién es, que es de un cliente y de un empleado a la vez, o una persona con dos domicilios. |
| `ck_domicilio_numero`, `ck_domicilio_cp` | Un número de puerta o un código postal con otra forma. |
| `ck_cliente_afiliado` (RN08) | Un afiliado sin número de afiliado. |
| `uq_tarifa_vigente` (S3, RN27) | Dos tarifas vigentes para el mismo espacio y la misma condición. Las del historial no chocan. |
| `ck_tarifa_vigencia` (RN27) | Una tarifa que deja de valer antes de empezar. |
| `uq_usuario_nombre`, `uq_empleado_dni` | Repetir un nombre de usuario o el DNI de un empleado. |
| `uq_usuario_empleado` (S8) | Que un empleado tenga dos usuarios. |
| `pk_perfil_permiso` | El mismo permiso dos veces en un perfil. |
| `ck_reserva_horario` | Una reserva que termina antes de empezar. |
| `ck_reserva_sillas`, `ck_reserva_mesas`, `ck_reserva_armado` (RN28, C20) | Más de 12 sillas por mesa, más de 50 mesas, o las mesas sin las sillas. |
| `ck_reserva_lleva_decoracion` (RN17) | Que diga que decoran sin la hora de ingreso, o al revés. |
| `ck_reserva_estado` | Un estado que no sea Pendiente, Confirmada, Cancelada o Vencida. |
| `uq_reserva_espacio` | El mismo espacio dos veces en una reserva. |
| `ck_dp_monto` | Un detalle de pago en cero o negativo. |
| `uq_pago_ticket`, `ck_pago_ticket` (RN32) | Usar un ticket en dos pagos, o un ticket con letras. |
| `ck_usuario_nombre` | Un nombre de usuario con espacios o tildes. |
| `ck_recuperacion_vence`, `ck_recuperacion_intentos` (RN29) | Un código de recuperación que vence antes de pedirse o con más de 5 intentos. |
| `ck_turno_fijo_horario`, `ck_turno_fijo_horas` (RN23) | Un turno fijo que termina antes de empezar o que no dura horas enteras. |
| `uq_reserva_turno_semana` (RN22) | Dos reservas del mismo turno fijo en la misma semana. |
| `ck_reserva_evento_oficial` (RN24) | Un evento oficial con cliente, con monto o sin el nombre de la actividad, y una reserva común sin cliente. |
| `ck_espacio_senia` (RN15, RN20) | Una cancha con seña mínima, o un salón, quincho o cantina sin ella. |
| FK sin `CASCADE` | Borrar un cliente con reservas (RN11), una reserva con pagos, un medio de pago ya usado, un perfil con usuarios o un usuario que registró algo (RN26). |

Además, ocho **triggers** frenan lo que una restricción no puede expresar. Cada uno falla con un mensaje
que empieza con la regla entre corchetes (por ejemplo `[PAGO] Un pago registrado no se puede borrar.`),
y la API lo devuelve como un error 422 con esa regla:

| Trigger | Qué impide |
| --- | --- |
| `trg_historial_sin_modificar`, `trg_historial_sin_borrar` (RN31) | Cambiar o borrar el historial de cambios, ni siquiera desde MySQL. |
| `trg_pago_sin_modificar`, `trg_pago_sin_borrar`, `trg_detalle_pago_sin_modificar`, `trg_detalle_pago_sin_borrar` (RN32) | Cambiar o borrar un pago registrado. |
| `trg_reserva_cliente_activo`, `trg_turno_fijo_cliente_activo` (RN11) | Registrar una reserva o un turno fijo a nombre de un cliente dado de baja. |

Los triggers se crean dentro de un bloque `DELIMITER //`: hay que correr el archivo entero (Workbench,
`source` o `mysql < archivo`), no copiar y pegar una parte en una consola que no lo entienda.

Para comprobarlas hay un script, `tests/restricciones.sql`, que intenta guardar 57 datos inválidos y
muestra cuáles rechazó la base. Cómo correrlo está en [`tests/README.md`](../tests/README.md).

La superposición de horarios (RN01) **no** se controla con una restricción: la controla la API dentro de
una transacción, bloqueando los espacios. La explicación está en `src/README.md`.

La descripción de cada tabla y cada columna está en
[`docs/diccionario-de-datos.md`](../docs/diccionario-de-datos.md).

Los datos marcados `[PRUEBA]` en `02_datos_iniciales.sql` son inventados: hay que reemplazarlos por los
reales del complejo antes de la presentación. La lista completa de lo que falta confirmar está en
[`docs/supuestos.md`](../docs/supuestos.md).
