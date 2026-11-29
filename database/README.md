# Base de datos

Scripts de MySQL 8 (8.0.16 o superior) del Sistema de Reservas del Complejo ATEP. Implementan el
**DER v8 del grupo** (29/11/2026): 15 tablas. El modelo relacional y los dos diagramas están en
[`docs/modelo-relacional.md`](../docs/modelo-relacional.md).

| Archivo | Qué hace |
| --- | --- |
| `01_esquema.sql` | Borra y vuelve a crear la base `atep_reservas` con sus 15 tablas, claves y restricciones. |
| `02_datos_iniciales.sql` | Carga espacios, tarifas, medios de pago, dos clientes con domicilio, dos empleados con sus usuarios, los perfiles con sus permisos y una reserva de ejemplo con su seña. |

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
| `admin` | `Admin.2026` | Laura Díaz, encargada de administración | Administrador: puede todo. |
| `administrativo` | `Atep.2026` | Pablo Ruiz, administrativo | Administrativo: clientes, reservas, turnos fijos y pagos (C18). |

En la tabla `usuario` no están las claves sino su hash: `AQAAAAIAAYagAAAA...` es el formato del
`PasswordHasher` de ASP.NET Core (PBKDF2 con sal). Por eso no se puede crear un usuario con un `INSERT`
escribiendo la clave: se crea desde la API, con `POST /api/usuarios`, que calcula el hash.

> `01_esquema.sql` **borra la base entera** si ya existe. Sirve para volver a empezar de cero, pero
> no lo corran sobre datos que quieran conservar.

## Qué controla la base sola

Las restricciones frenan los datos inválidos aunque la API tenga un error. Varias traducen los
supuestos del DER:

| Restricción | Qué impide |
| --- | --- |
| `uq_cliente_dni`, `uq_espacio_nombre`, `uq_tipo_pago_nombre` | Repetir un DNI o un nombre. Sin distinguir tildes: "Salon" choca con "Salón". |
| `uq_cliente_domicilio` (S6) | Que dos clientes compartan el mismo domicilio. |
| `ck_cliente_afiliado` (RN08) | Un afiliado sin número de afiliado. |
| `uq_tarifa_vigente` (S3, RN27) | Dos tarifas vigentes para el mismo espacio y la misma condición. Las del historial no chocan. |
| `ck_tarifa_vigencia` (RN27) | Una tarifa que deja de valer antes de empezar. |
| `uq_usuario_nombre`, `uq_empleado_dni` | Repetir un nombre de usuario o el DNI de un empleado. |
| `uq_usuario_empleado` (S8) | Que un empleado tenga dos usuarios. |
| `pk_perfil_permiso` | El mismo permiso dos veces en un perfil. |
| `ck_reserva_horario` | Una reserva que termina antes de empezar. |
| `ck_reserva_estado` | Un estado que no sea Pendiente, Confirmada, Cancelada o Vencida. |
| `uq_reserva_espacio` | El mismo espacio dos veces en una reserva. |
| `ck_dp_monto` | Un detalle de pago en cero o negativo. |
| `ck_turno_fijo_horario`, `ck_turno_fijo_horas` (RN23) | Un turno fijo que termina antes de empezar o que no dura horas enteras. |
| `uq_reserva_turno_semana` (RN22) | Dos reservas del mismo turno fijo en la misma semana. |
| `ck_reserva_evento_oficial` (RN24) | Un evento oficial con cliente, con monto o sin el nombre de la actividad, y una reserva común sin cliente. |
| `ck_espacio_senia` (RN15, RN20) | Una cancha con seña mínima, o un salón, quincho o cantina sin ella. |
| FK sin `CASCADE` | Borrar un cliente con reservas (RN11), una reserva con pagos, un medio de pago ya usado, un perfil con usuarios o un usuario que registró algo (RN26). |

Para comprobarlas hay un script, `tests/restricciones.sql`, que intenta guardar 34 datos inválidos y
muestra cuáles rechazó la base. Cómo correrlo está en [`tests/README.md`](../tests/README.md).

La superposición de horarios (RN01) **no** se controla con una restricción: la controla la API dentro de
una transacción, bloqueando los espacios. La explicación está en `src/README.md`.

La descripción de cada tabla y cada columna está en
[`docs/diccionario-de-datos.md`](../docs/diccionario-de-datos.md).

Los datos marcados `[PRUEBA]` en `02_datos_iniciales.sql` son inventados: hay que reemplazarlos por los
reales del complejo antes de la presentación. La lista completa de lo que falta confirmar está en
[`docs/supuestos.md`](../docs/supuestos.md).
