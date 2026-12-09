# Pruebas del sistema

| Prueba | Qué verifica | Dónde está |
| --- | --- | --- |
| Automáticas de la API | 242 casos que recorren cada requisito y cada regla de negocio por HTTP. | `PruebasApi/` |
| Restricciones de la base (MAN-02) | 67 intentos de guardar, cambiar o borrar datos que la base no debe permitir. | `restricciones.sql` |
| Vencimiento de reservas (MAN-01) | Que una reserva pendiente que no recibe la seña en 72 horas pasa a `Vencida` y ya no acepta pagos (C12). | Se hace a mano, más abajo. |
| Recorrido de las pantallas (MAN-03) | Que cada pantalla funcione con la API de verdad: reservar, cobrar, cancelar, cambiar un precio, los permisos de cada perfil, la validación de cada campo, el historial y la recuperación de la clave. | Se hace a mano, más abajo. |

Todas arrancan con **la base recién creada**: los casos dependen de los datos iniciales (los clientes
1 y 2, los espacios 1 a 7, los usuarios `admin` y `administrativo`), y cada corrida deja reservas,
pagos y usuarios cargados.

## Pruebas automáticas de la API

`PruebasApi` es un programa de consola que le manda pedidos a la API, igual que Swagger o el archivo
`.http`, y compara cada respuesta con lo esperado. No usa paquetes: alcanza con el SDK de .NET.

1. **Recreá la base.** Corré `database/01_esquema.sql` y `database/02_datos_iniciales.sql`.
2. **Levantá la API** en una terminal, desde la raíz del repositorio:

   ```bash
   dotnet run --project src/AtepReservas.Api
   ```

3. **Corré las pruebas** en otra terminal:

   ```bash
   dotnet run --project tests/PruebasApi
   ```

Cada caso ocupa un renglón, con `OK` o `FALLA`. Cuando un caso falla, debajo aparece el pedido, el
código que devolvió la API y la respuesta. La última línea es el resumen, que tiene que decir
`Resultado: 242 de 242 casos aprobados.`

Desde el Sprint 3 todo pide haber iniciado sesión (RN25). El programa arranca iniciando sesión como
`admin` (clave `Admin.2026`) y manda su token en cada pedido; algunos casos usan el token de otro
usuario, o ninguno, para probar los permisos. Si `admin` no puede entrar, avisa que hay que recrear la
base; si la API no tiene inicio de sesión, que es de una versión anterior.

Si la base no está recién creada, el programa avisa y no corre nada. También avisa si la API contesta
con un error: casi siempre es una base de una versión anterior, a la que le falta una tabla nueva. Si la API está en otra dirección,
se le pasa al final: `dotnet run --project tests/PruebasApi -- http://localhost:5000`.

Durante el caso SIM-06, en la consola de la API pueden aparecer líneas `fail:` con el texto
`Duplicate entry`. Es la base rechazando los clientes duplicados, que es lo que ese caso prueba.

### Cómo agregar un caso

Cada caso es una línea de `PruebasApi/Program.cs`. Por ejemplo:

```csharp
await p.Get("ESP-10", "RF01", "Espacio que no existe", "/api/espacios/9999", 404);
```

Lleva su código, el requisito o la regla que verifica, una descripción, el pedido y el código HTTP
esperado. Si hace falta, se agrega una condición sobre el JSON de la respuesta. Al sumar un caso,
agregá también su fila en la tabla de abajo y en [docs/requisitos.md](../docs/requisitos.md).

## Casos automáticos

La columna **Verifica** indica el requisito (RF, RNF), la regla (RN) o el supuesto (S, C) que cubre
el caso. Están explicados en [docs/requisitos.md](../docs/requisitos.md) y
[docs/supuestos.md](../docs/supuestos.md).

### Inicio de sesión y permisos

Van primero: si el inicio de sesión no anda, ningún otro caso puede andar. `admin` tiene el perfil
Administrador y `administrativo`, el perfil Administrativo, que no puede cambiar precios ni gestionar
usuarios (C18).

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| SES-01 | RN25 | Iniciar sesión con usuario y clave: devuelve el token, el perfil y sus nueve permisos | 200 |
| SES-02 | RN25 | Clave incorrecta | 401 |
| SES-03 | RN25 | Usuario que no existe: el mismo mensaje que con la clave incorrecta, así no se sabe qué usuarios hay | 401 |
| SES-04 | RN25 | Sin iniciar sesión no se puede consultar nada | 401 |
| SES-05 | RN25 | Con un token inventado, tampoco | 401 |
| SES-06 | RN25 | Quién inició sesión: su usuario, su empleado y su perfil | 200 |
| SES-07 | RN19 | Inicia sesión el administrativo: su perfil tiene tres permisos | 200 |
| SES-08 | RN19 | Consultar no pide permisos: el administrativo ve la lista de precios | 200 |
| SES-09 | RN12 | El administrativo no puede cambiar un precio: su perfil no tiene ese permiso | 403 |
| SES-10 | RN19 | Tampoco puede ver ni gestionar los usuarios | 403 |

### Espacios

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| ESP-01 | RF01 | Listar los espacios | 200 |
| ESP-02 | RF01 | Filtrar por tipo: hay 3 canchas | 200 |
| ESP-03 | RF02 | Los dos quinchos están libres ese día de 20 a 23 | 200 |
| ESP-04 | RF01 | Crear un espacio, con su seña mínima | 201 |
| ESP-05 | RF01 | Nombre repetido, aunque cambien tildes y mayúsculas | 409 |
| ESP-06 | RF01 | Espacio sin tipo | 400 |
| ESP-07 | RF01 | Modificar la capacidad y la seña mínima | 200 |
| ESP-08 | RF01 | Dar de baja un espacio | 204 |
| ESP-09 | RF01 | La baja es lógica: el espacio sigue, deshabilitado | 200 |
| ESP-10 | RF01 | Espacio que no existe | 404 |
| ESP-11 | RN15 | Cada espacio tiene su seña mínima: la del salón es $50.000 | 200 |
| ESP-12 | RN20 | Las canchas no tienen seña mínima | 200 |
| ESP-13 | RN15 | Un quincho sin seña mínima | 400 |
| ESP-14 | RN20 | Una cancha con seña mínima | 422 |

### Clientes

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| CLI-01 | RF04 | Listar los clientes | 200 |
| CLI-02 | RF04 | Buscar por DNI | 200 |
| CLI-03 | RF04 | Buscar por apellido sin tilde: «perez» encuentra a Pérez | 200 |
| CLI-04 | RF03 | Registrar una clienta afiliada con su domicilio: queda activa, con su fecha de alta y quién la registró | 201 |
| CLI-05 | RF03 | DNI que ya existe | 409 |
| CLI-06 | RN08 | Afiliado sin número de afiliado | 400 |
| CLI-07 | RF03 | DNI con puntos | 400 |
| CLI-08 | C8 | Cliente sin domicilio | 400 |
| CLI-09 | RF05 | Modificar teléfono y domicilio; al dejar de ser afiliada se quita el número | 200 |
| CLI-10 | RF05 | Cambiar el DNI por el de otro cliente | 409 |
| CLI-11 | RN11 | Dar de baja a un cliente que tiene una reserva por delante: primero hay que cancelarla | 409 |
| CLI-12 | RN11 | Dar de baja a un cliente sin reservas | 204 |
| CLI-13 | RN11 | El cliente no se borra: sigue existiendo, dado de baja (activo en false) | 404 |
| CLI-14 | RN11 | Entre los activos ya no aparece | 200 |
| CLI-15 | RN11 | A un cliente dado de baja no se le registran reservas (lo frena un trigger de la base) | 422 |
| CLI-16 | RN11 | Ni turnos fijos | 422 |
| CLI-17 | RN11 | Un DNI que ya está, aunque el cliente esté de baja: se avisa que hay que volver a darlo de alta | 409 |
| CLI-18 | RN11 | Volver a darlo de alta | 200 |

### Reservas

Las reservas que llevan seña nacen pendientes y no ocupan la fecha hasta que se paga (RN06); las de
canchas no llevan seña y nacen confirmadas (RN20). Por eso los choques (RN01) se prueban con la cancha.

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| RES-01 | RN05 | Reservar el Quincho 1: queda pendiente, con tarifa de no afiliado, la seña mínima del quincho ($20.000) y anotado quién la registró | 201 |
| RES-02 | RN06 | Sin seña no se guarda la fecha: otra reserva del Quincho 1 que se pisa (22 a 02) también entra | 201 |
| RES-03 | RN06 | Las reservas pendientes no ocupan: los dos quinchos siguen libres de 20 a 23 | 200 |
| RES-04 | RN20 | Cancha de fútbol de 18 a 20: no lleva seña, queda confirmada y se cobra por hora | 201 |
| RES-05 | RN01 | Otra reserva de la cancha que se pisa (19 a 21): rechazada, con el conflicto y otra cancha como alternativa | 409 |
| RES-06 | RN07 | Cancha que empieza justo cuando termina la otra (20 a 21), con tarifa de afiliada | 201 |
| RES-07 | RF02 | La cancha de fútbol ya no figura libre de 18 a 21; las otras dos canchas sí | 200 |
| RES-08 | RN03 | Más invitados (300) que la capacidad del quincho (50) | 422 |
| RES-09 | RF09 | El fin es anterior al inicio | 400 |
| RES-10 | C5 | Reserva con fecha pasada | 400 |
| RES-11 | RF09 | El mismo espacio dos veces en la reserva | 400 |
| RES-12 | RF09 | Cliente que no existe | 404 |
| RES-13 | RF09 | Espacio que no existe | 404 |
| RES-14 | RN07 | Cantina y cancha de básquet (21 a 04): la cantina por evento, la cancha por hora, y la seña es la de la cantina | 201 |
| RES-15 | RN17 | Ingreso para decorar posterior al inicio del evento | 400 |
| RES-16 | RF01 | Reservar un espacio dado de baja | 422 |
| RES-17 | RN17 | El ingreso para decorar ocupa el espacio: el salón no está libre la mañana del evento de los datos iniciales | 200 |
| RES-18 | RF11 | Calendario de ese día: las cuatro reservas, pendientes y confirmadas | 200 |
| RES-19 | RF11 | Reservas de un cliente: las dos de Juan | 200 |
| RES-20 | RF11 | Filtrar por estado: confirmadas, la de los datos iniciales y las dos de la cancha | 200 |
| RES-21 | RF13 | Modificar el horario (19 a 22) y los invitados: no choca consigo misma | 200 |
| RES-22 | RN01 | Modificar la cancha a un horario que se pisa con otra reserva confirmada | 409 |
| RES-23 | RN07 | Alargar la cancha a tres horas (17 a 20): el monto pasa a $150.000 | 200 |
| RES-24 | RN03 | Modificar a más invitados que la capacidad | 422 |
| RES-25 | RF12 | Reserva que no existe | 404 |
| RES-26 | RN23 | Cancha por una hora y media: las canchas se reservan por horas enteras | 422 |
| RES-27 | RN23 | Modificar la cancha a una hora y media | 422 |
| RES-28 | RN24 | Actividad del gremio: evento oficial, sin cliente, sin cargo, sin seña y confirmada | 201 |
| RES-29 | RN24 | El evento oficial ocupa el quincho como cualquier reserva | 409 |
| RES-30 | RN24 | Un evento oficial no va a nombre de un cliente | 422 |
| RES-31 | RN24 | Un evento oficial sin el nombre de la actividad | 400 |
| RES-32 | RF09 | Reserva sin cliente que no es un evento oficial | 400 |
| RES-33 | C19 | Salón y Quincho 1 en la misma reserva: la seña mínima es la suma de las dos ($70.000) | 201 |

### Pagos

PAG-09 a PAG-13 prueban la consecuencia de RN06: si dos reservas pendientes se pisan, se queda con la
fecha la primera que deja la seña, y la seña de la otra se rechaza sin registrar el pago.

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| PAG-01 | C3 | Pago menor a la seña: la reserva sigue pendiente | 201 |
| PAG-02 | RN15 | Pago con dos medios que completa la seña: la reserva queda confirmada | 201 |
| PAG-03 | RF16 | Pago mayor al saldo | 422 |
| PAG-04 | RF16 | Medio de pago que no existe | 422 |
| PAG-05 | RF16 | Pago sin detalles | 400 |
| PAG-06 | RF18 | Consultar los pagos: son dos, el segundo tiene dos detalles y cada uno dice quién lo cobró | 200 |
| PAG-07 | RF16 | Pagar el saldo completo | 201 |
| PAG-08 | RF16 | Pagar cuando ya no queda saldo | 422 |
| PAG-09 | RN06 | Sin seña entran dos reservas del Quincho 1 que se pisan: la de María, de 20 a 23... | 201 |
| PAG-10 | RN06 | ...y la de Juan, de 21 a 24 | 201 |
| PAG-11 | RN15 | María elige dejar $60.000 de seña (la mínima del quincho es $20.000): su reserva queda confirmada | 201 |
| PAG-12 | RN06 | La seña de Juan llega tarde: el horario ya está confirmado para María | 409 |
| PAG-13 | RN06 | El pago rechazado no quedó registrado: la reserva de Juan sigue pendiente y sin pagos | 200 |

### Cancelación

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| CAN-01 | RN10 | Cancelar una reserva | 200 |
| CAN-02 | RN10 | La reserva cancelada no se borra | 200 |
| CAN-03 | RF14 | Cancelar una reserva ya cancelada | 409 |
| CAN-04 | RF13 | Modificar una reserva cancelada | 409 |
| CAN-05 | RF16 | Registrar un pago en una reserva cancelada | 409 |
| CAN-06 | RN10 | El horario cancelado quedó libre: se puede volver a reservar la cancha de 20 a 21 | 201 |
| CAN-07 | RN09 | Cancelar una reserva con seña: pierde la seña que dejó y el pago sigue registrado | 200 |
| CAN-08 | RN10 | Con el Quincho 1 libre, ahora sí entra la seña de Juan | 201 |

### Tarifas

TAR-06 y TAR-07 prueban RN21: al cambiar una tarifa, las reservas que todavía no están pagadas del
todo pasan al precio nuevo; las pagadas conservan el suyo. TAR-05, TAR-11 y TAR-18 prueban el
historial (RN27): un precio que cambia o se quita no se borra, queda valiendo hasta ayer. Como esos
casos comparan contra la fecha de hoy, dependen del reloj de la computadora.

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| TAR-01 | RF07 | Lista de precios: 14 tarifas | 200 |
| TAR-02 | RF07 | Lista de precios para no afiliados | 200 |
| TAR-03 | S3 | Un espacio tiene dos tarifas, una por condición | 200 |
| TAR-04 | RN27 | Cambiar un precio: el nuevo vale desde ahora y queda anotado quién lo cambió | 200 |
| TAR-05 | RN27 | El precio anterior no se pierde: queda en el historial, valiendo hasta el momento del cambio | 200 |
| TAR-06 | RN21 | La reserva pagada del todo conserva su precio ($150.000) | 200 |
| TAR-07 | RN21 | La reserva con seña pero con saldo pasa al precio nuevo ($180.000) | 200 |
| TAR-08 | RN07 | Una reserva nueva usa la tarifa nueva ($180.000) | 201 |
| TAR-09 | RN27 | Cambiar el precio de la cantina para afiliados | 200 |
| TAR-10 | RN27 | Un segundo cambio el mismo día también es un precio nuevo: ninguno se pisa | 200 |
| TAR-11 | RN27 | En el historial de la cantina están los tres precios, cada uno con su desde y su hasta | 200 |
| TAR-12 | RF08 | Tarifa de un espacio que no existe | 404 |
| TAR-13 | RF08 | Condición que no existe (Jubilado) | 400 |
| TAR-14 | RF08 | Monto en cero | 400 |
| TAR-15 | RF08 | Quitar la tarifa de no afiliados de la cancha de pádel | 204 |
| TAR-16 | RN07 | Sin tarifa para su condición, el espacio no se puede reservar | 422 |
| TAR-17 | RF08 | Quitar una tarifa que no está | 404 |
| TAR-18 | RN27 | La tarifa quitada no se borra: queda en el historial, valiendo hasta el momento en que se quitó | 200 |
| TAR-19 | RF08 | Volver a definir la tarifa quitada | 200 |
| TAR-20 | RF07 | Tarifas de un espacio que no existe | 404 |
| TAR-21 | RN27 | Poner el mismo precio que ya está: no hay nada que cambiar | 422 |
| TAR-22 | RN31 | En la reserva queda el cambio de precio que trajo la tarifa: quién, cuándo, de cuánto a cuánto y por qué | 200 |

### Medios de pago

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| MED-01 | RF19 | Listar los medios de pago | 200 |
| MED-02 | RF19 | Crear un medio de pago | 201 |
| MED-03 | RF19 | Nombre repetido | 409 |
| MED-04 | RF19 | Dar de baja un medio de pago | 204 |
| MED-05 | RF19 | Ya no figura entre los activos | 200 |
| MED-06 | RF16 | Pagar con un medio dado de baja | 422 |
| MED-07 | RF19 | Volver a activarlo | 200 |
| MED-08 | RF16 | Ahora sí se puede pagar con ese medio | 201 |

### Turnos fijos

Juan juega al pádel todas las semanas. El turno reserva las semanas que empiezan antes del horizonte:
hoy más 52 semanas, que es `SemanasTurnoFijo` en `appsettings.json`. Si se cambia ese número, hay que
cambiarlo también en `Program.cs`, donde TUR-01 y TUR-02 calculan cuántas semanas esperar.

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| TUR-01 | RN22 | Turno fijo de pádel: reserva el mismo día y horario todas las semanas | 201 |
| TUR-02 | RN22 | Cada semana es una reserva de cancha: confirmada, sin seña y a $25.000 | 200 |
| TUR-03 | RN22 | Cuatro semanas después, la cancha de pádel sigue ocupada en ese horario | 200 |
| TUR-04 | RN01 | Otra reserva en una semana del turno: rechazada | 409 |
| TUR-05 | RN22 | Turno fijo en un espacio que no es cancha | 422 |
| TUR-06 | RN23 | Turno fijo de una hora y media | 422 |
| TUR-07 | RN22 | Una de las semanas ya está ocupada: el turno no se crea y dice con qué choca | 409 |
| TUR-08 | RN22 | Una semana no van: se cancela esa reserva y no pagan nada | 200 |
| TUR-09 | RN22 | Se paga cada vez que juegan | 201 |
| TUR-10 | RN22 | Dejan de venir: la baja cancela las semanas que vienen, salvo la que ya pagaron | 200 |
| TUR-11 | RN22 | Después de la baja, la cancha de pádel queda libre en ese horario | 200 |
| TUR-12 | C16 | La semana que ya pagaron sigue confirmada | 200 |
| TUR-13 | RF23 | Dar de baja un turno que ya está dado de baja | 409 |
| TUR-14 | RF23 | Turnos fijos activos: no queda ninguno | 200 |
| TUR-15 | RF23 | Con los dados de baja está el de pádel, con su fecha de baja | 200 |
| TUR-16 | RF23 | Turno fijo que no existe | 404 |

### Operaciones simultáneas

Estos casos mandan ocho pedidos iguales al mismo tiempo. Son los que prueban los bloqueos
(`SELECT ... FOR UPDATE`): sin ellos, se registran varias reservas del mismo horario o varios pagos
del mismo saldo. Las reservas se prueban en cinco tandas, porque que dos pedidos se crucen justo
depende del momento.

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| SIM-01 | RNF01 | 5 tandas de 8 reservas simultáneas de la misma cancha: en cada una se registra una sola | Una 201 y siete 409 por tanda |
| SIM-02 | RNF01 | En el calendario quedó una sola reserva de la cancha por día | 200 |
| SIM-03 | RNF01 | Reserva de una cancha para probar los pagos simultáneos | 201 |
| SIM-04 | RNF01 | 8 pagos simultáneos por el total de la reserva: se registra uno solo | Una 201 y siete 422 |
| SIM-05 | RNF01 | La reserva quedó pagada una sola vez | 200 |
| SIM-06 | RNF03 | 8 altas simultáneas de un cliente con el mismo DNI: se registra una sola | Una 201 y siete 409 |

### Empleados, usuarios y perfiles

Se registra una empleada, se le da un usuario con el perfil Administrativo y se prueba con su token:
lo que puede hacer, cómo un permiso nuevo vale sin volver a iniciar sesión y cómo la baja corta el
acceso en el momento (RN26). USU-27 cambia la clave de `administrativo`: para volver a correr las
pruebas hay que recrear la base, como siempre.

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| USU-01 | RN25 | Listar los usuarios: los dos de los datos iniciales | 200 |
| USU-02 | RN19 | Listar los perfiles, con sus permisos y cuántos usuarios los tienen | 200 |
| USU-03 | RN19 | Los permisos que se pueden repartir: nueve | 200 |
| USU-04 | RN25 | Registrar una empleada con su domicilio y su email: todavía no tiene usuario | 201 |
| USU-05 | RN25 | DNI de empleado repetido | 409 |
| USU-06 | RN25 | Clave de menos de 8 caracteres | 400 |
| USU-07 | RN25 | Nombre de usuario que ya existe, aunque cambien las mayúsculas | 409 |
| USU-08 | RN25 | Darle un usuario con el perfil Administrativo: la respuesta no incluye la clave | 201 |
| USU-09 | RN25 | Un empleado tiene un solo usuario | 409 |
| USU-10 | RN29 | La empleada inicia sesión con la clave que le puso el administrador: tiene que cambiarla | 200 |
| USU-11 | RN25 | Registra una reserva: queda anotado que la registró ella | 201 |
| USU-12 | RN12 | Su perfil no tiene el permiso para cambiar precios | 403 |
| USU-13 | RN19 | Se le agrega ese permiso al perfil Administrativo | 200 |
| USU-14 | RN19 | Con el mismo token, sin volver a iniciar sesión, ya puede cambiar el precio | 200 |
| USU-15 | RN19 | Nadie le puede quitar a su propio perfil el permiso de gestionar usuarios | 422 |
| USU-16 | RN19 | Permiso que no existe | 422 |
| USU-17 | RN26 | Nadie se puede dar de baja a sí mismo | 422 |
| USU-18 | RN26 | Dar de baja el usuario de la empleada | 204 |
| USU-19 | RN26 | Su token deja de valer en ese momento, aunque no haya vencido | 401 |
| USU-20 | RN26 | Tampoco puede volver a iniciar sesión | 401 |
| USU-21 | RN26 | El usuario no se borra: la reserva que registró sigue diciendo quién fue | 200 |
| USU-22 | RN26 | Volver a dar de alta el usuario | 200 |
| USU-23 | RN26 | Dar de baja a la empleada | 204 |
| USU-24 | RN26 | Con la empleada, su usuario también quedó dado de baja | 200 |
| USU-25 | RN26 | Con la empleada dada de baja, su usuario no se puede activar | 422 |
| USU-26 | RN25 | Cambiar la propia clave, con la clave actual equivocada | 422 |
| USU-27 | RN25 | Cambiar la propia clave | 204 |
| USU-28 | RN25 | Con la clave nueva, el administrativo vuelve a entrar | 200 |
| USU-29 | RN29 | Hasta que la cambie no puede hacer otra cosa: el administrador la conoce | 403 |
| USU-30 | RN29 | La cambia por una que sabe solo ella | 204 |
| USU-31 | RN29 | Ahora sí puede usar el sistema, con el mismo token | 200 |

### Validación de números y caracteres (01/12/2026)

Corrección de la cátedra (RNF09): un dato que es un número no acepta texto, y uno de texto no acepta
caracteres que no van. Cada caso manda un dato mal escrito y espera un 400 con el mensaje en el campo
que corresponde, salvo VAL-09, que prueba que un nombre con tildes y apóstrofo sí se acepta.

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| VAL-01 | RNF09 | Teléfono con letras: el teléfono lleva solo números | 400 |
| VAL-02 | RNF09 | Teléfono con guiones o espacios: también se rechaza | 400 |
| VAL-03 | RNF09 | DNI con una letra | 400 |
| VAL-04 | RNF09 | Nombre con números | 400 |
| VAL-05 | RNF09 | Apellido con símbolos | 400 |
| VAL-06 | RNF09 | Email sin arroba | 400 |
| VAL-07 | RNF09 | Número de puerta con letras (cuatrocientos) | 400 |
| VAL-08 | RNF09 | Código postal con letras de más | 400 |
| VAL-09 | RNF09 | Con tildes, apóstrofo y espacios de más: se acepta y se guarda prolijo | 201 |
| VAL-10 | RNF09 | Cantidad de invitados escrita con letras: tiene que ser un número | 400 |
| VAL-11 | RNF09 | Un monto con letras en un pago | 400 |
| VAL-12 | RNF09 | Un monto con tres decimales | 400 |
| VAL-13 | RNF09 | Número de ticket con letras | 400 |
| VAL-14 | RNF09 | Capacidad de un espacio escrita con letras | 400 |
| VAL-15 | RNF09 | Teléfono de un empleado con letras | 400 |

### Armado y decoración (01/12/2026)

El armado se elige de dos listas, mesas (hasta 50, C20) y sillas por mesa (hasta 12, RN28), y la
decoración es un sí o no con su hora de ingreso (RN17).

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| ARM-01 | RN28 | Reserva con el armado elegido de las listas (12 mesas de 10 sillas) y decoración desde la mañana | 201 |
| ARM-02 | RN28 | Trece sillas por mesa: cada mesa lleva como mucho 12 | 400 |
| ARM-03 | RN28 | Las mesas sin decir cuántas sillas llevan | 400 |
| ARM-04 | C20 | Más de 50 mesas | 400 |
| ARM-05 | RN17 | Dice que ingresan a decorar, pero sin decir cuándo | 400 |
| ARM-06 | RN17 | Una hora para decorar, pero dice que no decoran | 400 |
| ARM-07 | RN17 | Modificar: ya no decoran y cambian el armado a 15 mesas de 8 | 200 |

### Historial de cambios (01/12/2026)

Cada alta, cambio y baja queda anotada sola, con quién la hizo, cuándo, los valores de antes y de
después y el motivo (RN31).

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| HIS-01 | RN31 | La reserva de los datos iniciales: su alta, su espacio, el pago con sus dos medios y la confirmación | 200 |
| HIS-02 | RN31 | Una reserva nueva: el alta, cada modificación y cada pago, con quién los hizo | 200 |
| HIS-03 | RN31 | El armado que cambió queda con el valor de antes y el de después | 200 |
| HIS-04 | RN31 | Cancelar con un motivo: queda en el historial quién la canceló y por qué | 200 |
| HIS-05 | RN31 | La cancelación figura con el usuario, el estado de antes y el motivo | 200 |
| HIS-06 | RN31 | El historial de un cliente: el alta y los cambios de sus datos y de su domicilio | 200 |
| HIS-07 | RN31 | La búsqueda en todo el sistema: los cambios de precio, con quién los hizo | 200 |
| HIS-08 | RN31 | La búsqueda en todo el sistema pide el permiso HISTORIAL_CONSULTAR | 403 |
| HIS-09 | RN31 | El historial de una reserva lo ve cualquiera que haya iniciado sesión | 200 |
| HIS-10 | RN31 | No hay forma de borrar el historial desde la API (y la base tampoco lo deja) | 405 |

### Vueltas cerradas (01/12/2026)

Cada caso es una forma de «encontrarle la vuelta» al sistema que se probó y quedó cerrada: un evento
oficial sin permiso (RN33), un ticket usado dos veces o un pago borrado (RN32), horas de cancha que no
se pagan (RN34) y una reserva ya jugada que se pasa a otra fecha (RN35).

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| FRA-01 | RN33 | El administrativo no puede anotar un evento oficial, que no se cobra | 403 |
| FRA-02 | RN32 | Un ticket ya usado no se puede usar en otro pago | 409 |
| FRA-03 | RN32 | No hay forma de borrar un pago desde la API (y la base tampoco lo deja) | 405 |
| FRA-04 | RN34 | Una hora de cancha de básquet para Juan ($40.000) | 201 |
| FRA-05 | RN34 | La paga entera | 201 |
| FRA-06 | RN34 | Pagada del todo, la pasan a tres horas: las dos de más se cobran y aparece el saldo | 200 |
| FRA-07 | RN21 | Si la vuelven a una hora, el precio no baja de lo pagado (no se devuelve: C10) | 200 |
| FRA-08 | RN35 | Una cancha que empieza en unos segundos | 201 |
| FRA-09 | RN35 | Ya empezó: no se puede pasar a otra fecha (si no, se usaría dos veces lo que se pagó una) | 409 |

### Recuperación de la clave y bloqueo (01/12/2026)

Los casos REC leen el código del correo que deja la API en `src/AtepReservas.Api/correos-de-prueba`,
porque en la PC de desarrollo no hay servidor de correo. Si la API corre en otra carpeta, se le pasa al
programa como segundo argumento, o en la variable `ATEP_CORREOS`.

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| REC-01 | RN29 | Un empleado nuevo, con email | 201 |
| REC-02 | RN29 | Con un usuario y una clave inicial | 201 |
| REC-03 | RN29 | Pedir un código para un usuario que no existe: la misma respuesta que si existiera | 202 |
| REC-04 | RN29 | Pedir un código para ttorres: la misma respuesta, y el código le llega por email | 202 |
| REC-05 | RN29 | El correo es para el email del empleado y trae un código de 6 números | El correo, en la carpeta de prueba |
| REC-06 | RN29 | Con un código equivocado no se cambia la clave | 422 |
| REC-07 | RN29 | Con el código bien, pone una clave nueva | 204 |
| REC-08 | RN29 | El mismo código no sirve dos veces | 422 |
| REC-09 | RN29 | Entra con la clave nueva, que sabe solo él: no le pide cambiarla | 200 |
| REC-10 | RN29 | Pedir un código para admin | 202 |
| REC-11 | RN29 | Pedir otro enseguida: la misma respuesta, no un error | 202 |
| REC-12 | RN29 | El primer código quedó anulado por el segundo | 422 |

| Caso | Verifica | Qué se prueba | Respuesta esperada |
| --- | --- | --- | --- |
| BLO-01 | RN30 | Clave incorrecta, intento 1 de 5 | 401 |
| BLO-02 | RN30 | Clave incorrecta, intento 2 de 5 | 401 |
| BLO-03 | RN30 | Clave incorrecta, intento 3 de 5 | 401 |
| BLO-04 | RN30 | Clave incorrecta, intento 4 de 5 | 401 |
| BLO-05 | RN30 | Quinta clave incorrecta seguida: el usuario queda bloqueado | 401 |
| BLO-06 | RN30 | Bloqueado, ni siquiera entra con la clave correcta | 401 |
| BLO-07 | RN31 | El bloqueo queda en el historial, como algo que hizo el sistema | 200 |
| BLO-08 | RN29 | El administrador le pone una clave temporal: se levanta el bloqueo | 204 |
| BLO-09 | RN29 | Entra con la clave temporal, pero el sistema le pide cambiarla | 200 |
| BLO-10 | RN29 | Nadie se blanquea la clave a sí mismo: la propia se cambia sabiendo la actual | 422 |

## Pruebas manuales

### MAN-01 · Vencimiento de una reserva pendiente (RF15, C12)

Una reserva pendiente no ocupa la fecha (RN06), así que vencerla no libera nada: sirve para que no se
acumulen pendientes que nadie va a pagar. No se puede automatizar por HTTP, porque hay que simular que
pasaron varios días.

1. Con la base recién creada y la API andando, registrá una reserva con el pedido 3 del archivo
   `.http`. Le toca el id 2 y queda `Pendiente`. El campo `vencePendiente` muestra hasta cuándo se
   puede dejar la seña: 72 horas después.
2. En Workbench, simulá que pasaron cuatro días sin que se pague la seña:

   ```sql
   UPDATE atep_reservas.reserva SET fecha_registro = NOW() - INTERVAL 4 DAY WHERE id_reserva = 2;
   ```

3. Comprobá estos dos resultados:

   | Pedido | Resultado esperado |
   | --- | --- |
   | `GET /api/reservas/2` | El estado pasó a `Vencida` y `vencePendiente` quedó vacío. |
   | Pedido 4 del `.http` (pagar la seña) | 409, con `"regla": "ESTADO"`. |

### MAN-02 · Restricciones de la base (RNF03)

Con la base recién creada, corré el script desde Workbench o desde la consola:

```bash
mysql -u root -p --table -e "source tests/restricciones.sql"
```

Muestra una tabla con los 67 casos. Todos tienen que decir `OK: rechazado`, y el resumen,
`67 de 67 casos rechazados por la base`. En la consola de Windows las tildes de esa tabla pueden
verse mal; en Workbench se ven bien.

Los códigos van de R01 a R38 con saltos: R06, R07, R08 y R19 probaban los perfiles, permisos y usuarios
del DER v4, que se quitaron con el DER v5. Los códigos no se reutilizan, así que cuando esas tablas
volvieron con el DER v7 sus pruebas tomaron códigos nuevos: R25 a R33, junto con las del historial de
tarifas. R21 a R24 prueban lo que sumó el DER v6: los turnos fijos y las reservas sin cargo (desde la v8,
R24 prueba un evento oficial con monto). R34 a R38 prueban lo que sumó el DER v8: la seña mínima de
cada espacio y los eventos oficiales del gremio. R39 a R61 prueban lo que sumó el DER v9 con las
correcciones de la cátedra: el domicilio con su enumerado, los números y los caracteres de cada campo,
el armado, la decoración, el ticket, que un pago y el historial no se pueden cambiar ni borrar
(triggers), el código de recuperación y los clientes dados de baja. R01 a R05 se reescribieron, porque
en la v9 el domicilio apunta a su dueño y no al revés. R62 a R71 (09/12/2026) prueban que cada sí/no
rechace un 2: MySQL guarda `BOOLEAN` como un número, y solo el `CHECK` lo limita a 0 o 1. En la tabla
aparecen antes que R60 y R61, que van al final porque dejan de baja a un cliente.

El script no deja nada guardado, pero después hay que recrear la base: los intentos fallidos hacen
avanzar los id automáticos.

### MAN-03 · Recorrido de las pantallas (RNF08)

Con la base recién creada, la API corriendo y las pantallas levantadas (`frontend/README.md`):

| Paso | Qué hacer | Qué tiene que pasar |
| --- | --- | --- |
| 1 | Entrar con `admin` y una clave equivocada. | «Usuario o clave incorrectos.» |
| 2 | Entrar con `admin` / `Admin.2026`. | El inicio, con las reservas de hoy y de la semana. |
| 3 | Nueva reserva: Juan Pérez, el Quincho 1, mañana de 21:00 a 02:00. | El precio estimado es $150.000 con una seña de al menos $20.000, la del quincho. Se registra «Pendiente de seña». |
| 4 | En el detalle, registrar un pago de $30.000 en efectivo y otro medio, transferencia, por $20.000. | Un solo pago con dos medios. La reserva queda «Confirmada». |
| 5 | Otra nueva reserva para Juan Pérez, del Quincho 1, en el mismo horario. | La API la rechaza (RN01) y ofrece el Quincho 2. Al usarlo, se registra. |
| 6 | Agenda: el día de mañana. | Las dos reservas en sus filas; la del paso 5, con borde punteado. |
| 7 | Tarifas: cambiar la del Quincho 2 para no afiliados, con un motivo, y abrir el historial. | Pide confirmación. El precio nuevo vale desde ahora y el anterior, hasta el momento del cambio, los dos con la hora. La reserva del paso 5, que no tiene pagos, pasa al precio nuevo. |
| 8 | Cancelar la reserva del paso 5. | Queda «Cancelada» y el horario vuelve a estar libre en Disponibilidad. |
| 8 bis | Cancelar la reserva del paso 3, que ya tiene pagos. | Avisa que lo pagado no se devuelve y ofrece «Pasar a otra fecha». Al pasarla a la semana que viene, sigue «Confirmada» y con sus pagos (RN09). |
| 8 ter | Nueva reserva: marcar «Evento oficial del gremio», el salón, y de nombre «Asamblea de delegados». | No pide cliente y el total es $0. Se registra «Confirmada» y la agenda la muestra como evento oficial (RN24). |
| 8 quater | Espacios: modificar el Quincho 1. | Pide la seña mínima; si se cambia el tipo a Cancha, el campo desaparece (RN15, RN20). |
| 9 | Salir y entrar con `administrativo` / `Atep.2026`. | El menú no tiene Usuarios ni Historial de cambios, en Tarifas no aparece Cambiar y la nueva reserva no ofrece «Evento oficial del gremio» (RN33). |
| 10 | Con la ventana angosta, como en un celular. | El menú se abre con el botón «Menú» y las tablas se pueden deslizar. |
| 11 | Clientes, «Cliente nuevo»: escribir letras en el DNI y en el teléfono, y números en el nombre. | No entran, y aparece un aviso que dice qué se acepta. Al registrar con campos vacíos, cada uno dice qué falta (RNF09). |
| 12 | Registrar el cliente bien, abrirlo y ver «Historial de cambios». Después, darlo de baja. | El alta y el domicilio, con quién los cargó. La baja pide confirmación; dado de baja, ya no aparece entre los activos (RN11, RN31). |
| 13 | En el detalle de una reserva, registrar un pago con un ticket, y otro pago con el mismo ticket. | Cada pago pide confirmación. El segundo da error: un ticket no se usa dos veces (RN32). Abajo, el historial muestra el pago y quién lo registró. |
| 14 | Historial de cambios (como `admin`): filtrar por «El sistema». | Solo lo que hizo el sistema solo: vencimientos, bloqueos, renovaciones (RN31). |
| 15 | Salir, «¿Te olvidaste la clave?», usuario `administrativo`. Abrir el correo en `src/AtepReservas.Api/correos-de-prueba` y poner el código y una clave nueva. | Vuelve al inicio de sesión con el usuario escrito, y entra con la clave nueva (RN29). |
| 16 | Entrar 5 veces con una clave equivocada. | A la quinta, avisa que el usuario quedó bloqueado 15 minutos (RN30). |
| 17 | Como `admin`, en Usuarios, poner una clave temporal al usuario bloqueado, y entrar con ella. | Pide confirmación. Al entrar, solo muestra «Mi cuenta», sin menú, hasta cambiar la clave (RN29). |

## Registro de corridas

Anotá cada corrida completa, sobre todo antes de una entrega.

| Fecha | Quién | Automáticas | MAN-01 | MAN-02 | MAN-03 | Observaciones |
| --- | --- | --- | --- | --- | --- | --- |
| 29/11/2026 | Claude, con Matías | 169 de 169 | OK | 34 de 34 | OK | Primera corrida con los paquetes de NuGet de verdad (antes se compilaba contra declaraciones de prueba). MAN-01 con `curl` y la consola de MySQL: la reserva pasó a `Vencida` y el pago de la seña dio 409 `ESTADO`. MAN-03, pasos 1 a 10 y 8 bis a 8 quater, con un navegador automático contra la API real. |
| 04/12/2026 | Claude, con Matías | 242 de 242 | OK | 57 de 57 | OK | Correcciones de la cátedra del 01/12/2026. MAN-03, pasos 1 a 17, con dos recorridos de un navegador automático contra la API real (60 controles: validación de cada campo, confirmaciones, avisos, historial, recuperación de la clave, bloqueo y clave temporal). Los pedidos del `.http` (0 a 69) dieron todos el código que dicen. |
| 09/12/2026 | Claude, con Matías | 242 de 242 | — | 67 de 67 | — | Los sí/no con su `CHECK` (R62 a R71) y `tarifa.vigente` como `BOOLEAN`. Con el esquema anterior, R62 a R68 y R71 daban «FALLA: la base lo aceptó». MAN-01 y MAN-03 no se repitieron: el cambio no toca la API ni las pantallas. |
|  |  | de 242 |  | de 67 |  |  |
