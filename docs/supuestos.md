# Supuestos sin confirmar

El sistema está programado como si todos los supuestos de esta página estuvieran confirmados, pero
todavía no se validaron con el complejo. Cada fila dice qué hace hoy el sistema y dónde se cambia si el
complejo responde otra cosa.

Lo que sí confirmó el complejo en la entrevista del 16/10/2026 son las reglas RN01, RN05, RN08, RN15,
RN16 y RN17. El 20/11/2026 confirmó además que no hay sitio web: el sistema lo usa una sola persona de
la administración, en una computadora. El 23/11/2026 respondió las preguntas de esta página: de ahí
salen las reglas RN06, RN07, RN09, RN20, RN21 y RN22, y la confirmación de S2 y S3. El 25/11/2026
respondió las siguientes: cómo funcionan los turnos fijos (RN22), que la seña es un mínimo que el
cliente decide superar (RN15), que las canchas se reservan por horas enteras (RN23) y que las
actividades del gremio no se cobran (RN24). Ese mismo día la cátedra pidió que el empleado que usa el
sistema esté registrado y entre con su usuario y su clave (RN25): vuelven los usuarios, los perfiles y
los permisos (RN19 y RN12), y A3 queda sin efecto. El 29/11/2026 respondió las últimas preguntas: la
seña mínima depende del espacio (RN15), lo pagado no se devuelve y lo único que se ofrece es pasar la
reserva a otra fecha (RN09), las actividades del gremio se anotan como evento oficial (RN24), un turno
fijo no se da si alguna semana ya está ocupada (RN22) y la atención por WhatsApp sigue en pie (A2). El
01/12/2026, en la presentación, la cátedra pidió correcciones: validar los números y los caracteres,
que los clientes se den de baja en lugar de borrarse (RN11), el armado con sillas por mesa hasta 12
(RN28), recuperar la clave (RN29), un historial de cambios con quién hizo cada cosa (RN31) y que al
sistema «no se le encuentre la vuelta»: de ahí salen RN30 y RN32 a RN35. Lo confirmado y lo que quedó
sin efecto está al final, en [Confirmados](#confirmados) y [Descartados](#descartados).

## Cómo se usa

- **Para encontrar un supuesto en el código**, buscá la palabra `SUPUESTO` seguida de su código, por
  ejemplo `SUPUESTO C12`. En VS Code es Ctrl+Shift+F. Están marcados en `src/` y en `database/`.
- **Cuando el complejo confirma uno**, pasalo a la tabla [Confirmados](#confirmados) y sacale la marca
  `SUPUESTO` en el código.
- **Cuando el complejo dice otra cosa**, cambialo donde indica la tabla, ajustá su caso de prueba y
  anotalo en la [bitácora](bitacora.md).
- **Cuando la respuesta lo deja sin efecto**, pasalo a [Descartados](#descartados) con el motivo. Los
  códigos no se reutilizan.

La columna **Costo** dice cuánto trabajo es cambiarlo:

- **Bajo:** un valor de configuración o un dato.
- **Medio:** código de un service y sus pruebas.
- **Alto:** cambian tablas de la base, y con ellas el código que las usa.

## Reglas de negocio pendientes

Son las reglas que en el relevamiento figuran como «Pendiente».

| Código | Qué hace hoy el sistema | Dónde está | Si el complejo dice otra cosa | Costo |
| --- | --- | --- | --- | --- |
| RN03 | Rechaza la reserva si los invitados superan la capacidad sumada de los espacios elegidos. | `ReservaService.ValidarCapacidad` | Se quita la validación, o se compara contra un solo espacio. | Bajo |
| RN10 | Cancelar no borra la reserva: pasa a `Cancelada`, libera el horario y sus pagos quedan registrados. | `ReservaService.CancelarAsync` | Si hubiera que borrarlas, se borran también sus pagos y se pierde el historial. | Medio |
| RN26 | Un empleado o un usuario no se borra: se da de baja. Dado de baja, no puede iniciar sesión y su token deja de valer en ese momento. Dar de baja a un empleado da de baja también su usuario. | `UsuarioService.DarDeBajaAsync`, `EmpleadoService.DarDeBajaAsync` y `AccesoService.CargarAsync`; las claves foráneas a `usuario` | Para borrarlos habría que decidir qué pasa con lo que registraron: hoy las claves foráneas no lo permiten. | Medio |
| RN27 | Cuando un precio cambia, el anterior no se pisa: queda en el historial con la fecha y la hora en que valió. Dos cambios el mismo día son dos precios distintos, y quitar una tarifa también la cierra sin borrarla (01/12/2026: antes, una corrección del mismo día pisaba el precio y no quedaba rastro). | `TarifaService.GuardarAsync` y `EliminarAsync`; tabla `tarifa` (`fecha_desde`, `fecha_hasta` y `uq_tarifa_vigente`) | Si el historial no les sirve, se vuelve a una sola fila por espacio y condición, como en el DER v6. | Alto |
| RN32 | Un pago registrado no se modifica ni se borra: si hubo un error, queda a la vista. Un número de ticket no se usa en dos pagos. | `PagoService.RegistrarAsync`; `uq_pago_ticket` y los triggers `trg_pago_*` y `trg_detalle_pago_*` | Si hace falta corregir un pago mal cargado, se agrega una anulación (un movimiento en negativo, con su motivo y su usuario), nunca un cambio del pago: así queda el rastro. | Medio |
| RN33 | Un evento oficial del gremio no se cobra, así que registrarlo pide un permiso aparte, `EVENTOS_OFICIALES`. En los datos iniciales lo tiene solo el perfil Administrador. | `ReservasController.Crear`; `Seguridad/Permisos.cs` | Si la administración también tiene que poder, se le da el permiso al perfil Administrativo desde la pantalla Usuarios, sin tocar el código. | Bajo |
| RN34 | Si una reserva de cancha ya pagada del todo se alarga, las horas de más se cobran al precio vigente: el saldo vuelve a aparecer. Si se acorta, no se devuelve nada (RN09). | `ReservaService.ModificarAsync` | Si las horas de más no se cobran, se quita ese cálculo (pero entonces se podría pagar una hora y jugar tres). | Bajo |
| RN35 | Una reserva que ya empezó no se modifica: si se pudiera pasar a otra fecha, lo que se pagó una vez se usaría dos veces. | `ReservaService.ModificarAsync` | Se quita el control, o se permite solo a un perfil con un permiso nuevo. | Bajo |

## Supuestos del modelo de datos

Vienen del DER, con el mismo código. S1 quedó resuelto en la v2, S7 se descartó en la v5, S2 y S3 los
confirmó el complejo y S5 se descartó el 23/11/2026: hay turnos fijos, y el DER v6 los suma con la tabla
`turno_fijo`. S8 aparece en la v7, con los usuarios.

| Código | Qué hace hoy el sistema | Dónde está | Si el complejo dice otra cosa | Costo |
| --- | --- | --- | --- | --- |
| S4 | La afiliación es un dato del cliente. No se controla su vencimiento ni el grupo familiar. | Tabla `cliente`, columnas `es_afiliado` y `nro_afiliado` | Pasa a una tabla AFILIACION con su vigencia. | Alto |
| S6 | Cada cliente tiene un solo domicilio, y no lo comparte con nadie. Lo mismo cada empleado. Desde la v9 la clave foránea está en DOMICILIO (`id_cliente` o `id_empleado`, según `tipo_titular`), con `UNIQUE`. | Tabla `domicilio`; `ClienteService.CrearAsync` y `EmpleadoService.CrearAsync` | Si hace falta más de uno por persona, se quitan los `UNIQUE` de `domicilio.id_cliente` e `id_empleado`, y la API y las pantallas pasan a manejar una lista. | Medio |
| S8 | Cada empleado tiene como mucho un usuario, y cada usuario un solo perfil. | Tabla `usuario`: `uq_usuario_empleado` e `id_perfil` | Si alguien necesita dos perfiles, la relación pasa a ser muchos a muchos, con una tabla USUARIO_PERFIL. | Alto |

## Supuestos del código

Aparecieron al programar: son decisiones que el relevamiento no cubre. C2, C4 y C7 se resolvieron el
23/11/2026; C1, C5, C9 y C11, el 25/11/2026, y C13, C14, C15 y C17, el 29/11/2026. C18 apareció al
volver los usuarios; C19, al programar las respuestas del 29/11/2026, y C20, con las correcciones del
01/12/2026.

| Código | Qué hace hoy el sistema | Dónde está | Si el complejo dice otra cosa | Costo |
| --- | --- | --- | --- | --- |
| C3 | La seña se puede completar en varios pagos. La reserva se confirma cuando lo pagado alcanza la seña mínima. | `PagoService.RegistrarAsync` | Se exige que el primer pago cubra la seña mínima. | Bajo |
| C6 | Los espacios de una reserva no se cambian: se cancela y se registra otra. | `ReservaService.ModificarAsync` | Se permite cambiarlos y se recalcula el monto. | Medio |
| C8 | El domicilio es obligatorio para registrar un cliente: calle, número y localidad. | `ClienteGuardarDto`; la fila de `domicilio` con `tipo_titular` = Cliente (DER v9) | Se vuelve opcional en `ClienteGuardarDto`: desde la v9, la base ya acepta un cliente sin domicilio. | Bajo |
| C10 | Cuando un monto se recalcula (RN21), nunca queda por debajo de lo que ya se pagó, y solo se recalculan las reservas que todavía no empezaron. | `ReservaService.ActualizarMontosAsync` y `ModificarAsync` | Se cambia la condición en esos dos métodos. | Bajo |
| C12 | Una reserva pendiente que no recibe la seña en 72 horas pasa sola a `Vencida`. El complejo no reserva sin seña (RN06): la pendiente es solo el paso entre cargar la reserva y cargar su seña, que lo normal es hacer juntos. Si alguna queda sin seña, vence, para que no se acumulen. | `appsettings.json`, `Reglas:HorasVencimientoPendiente` | Se cambia el número de horas. Con 0, las pendientes no vencen. | Bajo |
| C16 | Un turno fijo tiene reservadas las próximas 52 semanas, y el sistema las va renovando solo. Si al renovar una semana la cancha ya está ocupada en ese horario, esa semana se saltea (solo puede pasar si alguien reservó esa cancha a más de 52 semanas: al pactar el turno no puede haber semanas ocupadas, RN22). Al darlo de baja se cancelan las semanas que vienen, salvo las que ya se pagaron. | `TurnoFijoService` (`ExtenderAsync` y `DarDeBajaAsync`); `Reglas:SemanasTurnoFijo` | Las semanas se cambian en `appsettings.json`. Si la baja tiene que cancelar también las pagadas, se quita esa condición en `DarDeBajaAsync`. | Bajo |
| C18 | Hay dos perfiles. El Administrador puede todo. El Administrativo registra clientes, reservas, turnos fijos y pagos, pero no cambia precios (RN12), espacios, medios de pago ni usuarios. Consultar no pide permiso. | `database/02_datos_iniciales.sql` (tabla `perfil_permiso`); `Seguridad/Permisos.cs` | Se cambia sin tocar el código, con `PUT /api/perfiles/{id}/permisos`, o se crea otro perfil con `POST /api/perfiles`. | Bajo |
| C19 | La seña mínima de cada espacio es un monto que carga la administración, según su valor. Si una reserva junta varios espacios con seña (por ejemplo, el salón y un quincho), la mínima es la suma de las de cada uno, porque «la seña se calcula con todo» (C9). Los $50.000 de la entrevista son los del salón. | `CalculoDeSenia.Minima`; columna `espacio.senia_minima` | Si es un porcentaje del precio, se calcula en `CalculoDeSenia.Minima` y la columna sobra. Si cambia según la condición del cliente o con cada precio, pasa a la tabla `tarifa`. Si en una reserva de varios espacios vale la más alta y no la suma, se cambia el `Sum` por un `Max`. | Medio |
| C20 | Una reserva lleva como mucho 50 mesas: la lista de la pantalla va de 1 a 50. El complejo no dijo cuántas mesas tiene. Las sillas por mesa van de 1 a 12 (RN28). | `ck_reserva_mesas` en la base; `ReservaModificarDto.CantidadMesas` en la API; `camposArmado` en `frontend/src/componentes.js` | Se cambia el 50 en esos tres lugares. | Bajo |

## Reglas candidatas que el sistema no aplica

Estaban en la primera lista del relevamiento y no pasaron a las reglas para presentar. Si el complejo
confirma alguna, hay que programarla. RN09 pasó a ser una regla y RN13 se descartó el 23/11/2026.

| Regla | Qué pasa hoy en el sistema |
| --- | --- |
| RN02, margen entre eventos | No hay margen: una reserva puede empezar a la misma hora en que termina la anterior del mismo espacio. |
| RN04, anticipación mínima y máxima | No hay límites: se acepta cualquier fecha futura. |
| RN14, restricciones para no afiliados | No hay: cualquier cliente reserva cualquier espacio que tenga tarifa para su condición. |

## Alcance asumido

No queda ningún supuesto de alcance abierto. A2 (WhatsApp) se resolvió el 29/11/2026: la atención por
WhatsApp sigue en pie y el grupo decidió dejar su funcionalidad para una versión futura (está en
[Confirmados](#confirmados)).

A1 (sin pantallas) se descartó el 29/11/2026: para presentar el sistema funcionando se hicieron las
pantallas, en `frontend/`. Son para la administración en su computadora, no un sitio web (lo
confirmó el complejo el 20/11/2026).

A3 (sin login) se descartó el 25/11/2026: la cátedra pidió que el empleado que usa el sistema esté
registrado con usuario y clave, aunque hoy sea una sola persona, porque esa persona puede cambiar y hay
que saber quién registró cada cosa.

Cuando estos puntos se cierren, hay que actualizar el README principal para que diga lo mismo.

## Datos de prueba

Estos datos de `database/02_datos_iniciales.sql` son inventados. En el archivo, la mayoría está
marcada `[PRUEBA]`:

- Los nombres, las capacidades y las descripciones de los espacios.
- Trece de las catorce tarifas. La única real es la del salón para afiliados, $350.000. Las de las
  canchas son por hora (RN07).
- Las señas mínimas de los quinchos ($20.000) y de la cantina ($25.000). La del salón, $50.000, sale
  de la entrevista (C19). Las canchas no llevan seña (RN20).
- Los medios de pago: Efectivo y Transferencia.
- Los dos clientes y la reserva de ejemplo (15 mesas de 10 sillas, con decoración), y las seis filas del
  historial de cambios de esa reserva: su alta, su espacio, el pago de la seña con sus dos medios y la
  confirmación.
- Los dos empleados y sus usuarios, `admin` (clave `Admin.2026`) y `administrativo` (clave `Atep.2026`).
  En la base solo está el hash de cada clave. Qué permisos tiene cada perfil es C18. Sus emails
  (`laura.diaz@ejemplo.com` y `pablo.ruiz@ejemplo.com`) son inventados: sirven para probar la
  recuperación de la clave, que en la PC de desarrollo deja el correo en una carpeta (RN29).
- La fecha desde la que valen las tarifas, el 16/10/2026: es la de la entrevista.

## Para preguntar cuando se pueda

Las preguntas del 23/11/2026, del 25/11/2026 y del 29/11/2026 ya tienen respuesta (están en
[Confirmados](#confirmados)). Van primero las más caras de cambiar después:

1. ¿Cuál es la seña mínima de cada quincho y de la cantina? ¿Los $50.000 de la entrevista eran los del
   salón? (C19)
2. Si una reserva junta el salón y un quincho, ¿la seña mínima es la suma de las dos? (C19)
3. Para pasar una reserva a otra fecha, ¿hay algún límite: cuántas veces, o con cuánta anticipación?
   (RN09)
4. ¿Quiénes van a usar el sistema? ¿Todos pueden cargar precios, o solo el encargado? (C18 y RN12)
5. ¿Les sirve que el sistema guarde los precios anteriores, con las fechas en que valieron? (RN27)
6. ¿Cuántas mesas tiene el complejo para armar un evento? (C20)
7. Si se carga mal un pago, ¿cómo lo corrigen hoy? El sistema no deja cambiarlo ni borrarlo. (RN32)
8. ¿Quién puede anotar una actividad del gremio, que no se cobra? (RN33)
9. Si alargan una reserva de cancha que ya pagaron, ¿se cobran las horas de más? (RN34)

## Confirmados

Al confirmar un supuesto, se mueve acá.

| Código | Fecha | Quién lo confirmó | Qué se cambió en el sistema |
| --- | --- | --- | --- |
| Sitio web | 20/11/2026 | Emiliano Lopez, desde el complejo | No hay sitio web: el sistema lo usa una sola persona de la administración, en una computadora. Se quitaron las tablas `usuario`, `perfil`, `permiso` y `empleado` (DER v5) y el login (A3). Volvieron el 25/11/2026, a pedido de la cátedra (RN25). Lo que quedó sin efecto está en [Descartados](#descartados). |
| S2 | 23/11/2026 | Emiliano Lopez, desde el complejo | Las canchas se alquilan por horas. Nada que cambiar: cada reserva ya tenía fecha y hora de inicio y de fin. |
| S3 | 23/11/2026 | Emiliano Lopez, desde el complejo | El precio no cambia por día ni por horario: hay uno solo por espacio y condición. Nada que cambiar en la tabla `tarifa`. |
| RN06 | 23/11/2026 | Emiliano Lopez, desde el complejo | Sin seña no se reserva la fecha. Antes una pendiente guardaba el lugar 72 horas; ahora solo ocupan las confirmadas, y el pago que completa la seña vuelve a controlar que el horario siga libre (casos RES-02, RES-03 y PAG-09 a PAG-13). El vencimiento quedó como limpieza, en C12. |
| RN07 | 23/11/2026 | Emiliano Lopez, desde el complejo | Las canchas se cobran por las horas que se usan; los demás espacios, por evento. El cálculo está en `CalculoDeReserva.Monto` (casos RES-04, RES-06, RES-14 y RES-23). |
| RN09 (era C7) | 23/11/2026 | Emiliano Lopez, desde el complejo | Si alguien cancela, la seña se la queda el complejo. No cambió el cálculo: los pagos ya quedaban registrados (caso CAN-07). Lo que pasa con lo pagado de más quedó en C13. |
| RN17 | 23/11/2026 | Emiliano Lopez, desde el complejo | El ingreso para decorar ocupa el espacio; por eso se coordina para que no se pise con otra reserva. La superposición se controla desde `ingreso_decoracion` (caso RES-17). Lo de los viernes sigue en C1. |
| RN20 (era C2) | 23/11/2026 | Emiliano Lopez, desde el complejo | Las canchas no llevan seña: una reserva solo de canchas nace `Confirmada` y su seña requerida es 0 (caso RES-04). |
| RN21 (era C4) | 23/11/2026 | Emiliano Lopez, desde el complejo | Con la seña se congela la fecha, no el precio: el precio se congela cuando se paga todo («si no cancelaste», en el sentido de pagar el total). Al cambiar una tarifa se recalculan las reservas futuras que no están pagadas del todo, y al modificar una reserva, también (casos TAR-06, TAR-07 y RES-23). |
| RN22 (era S5) | 23/11/2026 | Emiliano Lopez, desde el complejo | Suele haber turnos fijos en las canchas. Todavía no se programó: falta saber cómo funcionan (preguntas 1 y 2). |
| C5, en parte | 23/11/2026 | Emiliano Lopez, desde el complejo | Hay que pasar al sistema las reservas que ya tiene el complejo. C5 sigue en la tabla de supuestos hasta saber si también las que ya pasaron (pregunta 4). |
| C1 | 25/11/2026 | Emiliano Lopez, desde el complejo | Los eventos se hacen cualquier día, normalmente viernes, sábados y domingos, y pueden entrar a decorar antes del evento: RN17 vale cualquier día. Nada que cambiar: ya se aceptaba. |
| C5 | 25/11/2026 | Emiliano Lopez, desde el complejo | Solo hay que pasar al sistema las reservas que vienen, así que no hace falta cargar fechas pasadas. Nada que cambiar: se cargan como cualquier reserva, y su seña como un pago con su número de ticket. |
| C9 | 25/11/2026 | Emiliano Lopez, desde el complejo | Si una reserva junta dos espacios, uno de ellos una cancha, la seña es una sola, sobre toda la reserva. Nada que cambiar (caso RES-14). |
| RN06 | 25/11/2026 | Emiliano Lopez, desde el complejo | No anotan nada sin seña. Nada que cambiar: en el sistema la reserva y su seña se cargan una después de la otra, y si alguna queda sin seña vence sola (C12). |
| RN09 | 25/11/2026 | Emiliano Lopez, desde el complejo | Quien cancela pierde la seña, sea cual sea el monto que dejó. Nada que cambiar (caso CAN-07). Lo que pasa con el saldo ya pagado quedó en C13. |
| RN15 | 25/11/2026 | Emiliano Lopez, desde el complejo | La seña la decide quien reserva: el complejo pide un mínimo y cada cliente elige cuánto deja. La seña requerida pasa a ser el mínimo, $50.000; antes era el 50 % del total (casos RES-01, RES-14 y PAG-09 a PAG-11). |
| RN22 | 25/11/2026 | Emiliano Lopez, desde el complejo | Un turno fijo se pacta con una semana de anticipación, ocupa la cancha todas las semanas en el horario pactado y dura hasta que dejan de venir. Se paga cada vez que juegan y, si una semana no van, avisan y no pagan. Se programó: tabla `turno_fijo` (DER v6), `/api/turnos-fijos` y los casos TUR-01 a TUR-16. |
| RN23 (era C11) | 25/11/2026 | Emiliano Lopez, desde el complejo | No se reserva una hora y media de cancha: siempre horas enteras. El sistema rechaza las reservas de cancha que no duran horas enteras (casos RES-26, RES-27 y TUR-06). |
| RN24 | 25/11/2026 | Emiliano Lopez, desde el complejo | Las actividades del gremio no se cobran: se prestan de cortesía. Se suma `reserva.sin_cargo` (DER v6): monto 0, sin seña y confirmada (casos RES-28 y RES-29). |
| RN25 | 25/11/2026 | La docente de Programación IV, al revisar el DER | El empleado que usa el sistema tiene que estar registrado y entrar con su usuario y su clave, aunque hoy sea una sola persona: puede cambiar, y hay que saber quién registró cada cosa. Vuelven las tablas `empleado` y `usuario`, y `reserva`, `pago`, `turno_fijo` y `tarifa` guardan quién las registró (DER v7). Inicio de sesión con token (RF20, casos SES-01 a SES-07). A3 queda sin efecto. |
| RN19 | 25/11/2026 | La docente de Programación IV, al revisar el DER | Con los usuarios vuelven sus perfiles y permisos: tablas `perfil`, `permiso` y `perfil_permiso`, esta vez sin jerarquía (S7 sigue descartado). Cada acción que registra o cambia algo pide un permiso (RF21, casos SES-08 a SES-10 y USU-12 a USU-16). Qué permisos tiene cada perfil es C18. |
| RN12 | 25/11/2026 | Vuelve con los permisos (RN19) | El jefe define los precios y la administración los carga (20/11/2026). Con los permisos, el sistema vuelve a controlar quién los cambia: hace falta `TARIFAS_GESTIONAR`, que en los datos iniciales tiene solo el perfil Administrador (C18; casos SES-09, USU-12 y USU-14). |
| RN15 (era C15) | 29/11/2026 | Emiliano Lopez, desde el complejo | La seña mínima no es la misma para todos: depende del valor del espacio. Se suma `espacio.senia_minima` (DER v8), que se carga en la pantalla Espacios; las canchas no tienen, porque no llevan seña (RN20). Reemplaza a `Reglas:SeniaMinima` (casos RES-01, RES-14, RES-33, PAG-09 a PAG-11 y ESP-11 a ESP-14). Cómo se suman las de varios espacios es C19. |
| RN09 (era C13) | 29/11/2026 | Emiliano Lopez, desde el complejo | Una vez pagado, no se devuelve: ni la seña ni el saldo. Lo único que queda es pasar la reserva a otra fecha. En la API no cambió nada: los pagos ya quedaban como estaban (caso CAN-07) y la modificación ya permitía cambiar la fecha sin tocarlos. En las pantallas, cancelar una reserva con pagos ofrece primero «Pasar a otra fecha» (MAN-03). |
| RN24 (era C14) | 29/11/2026 | Emiliano Lopez, desde el complejo | Las actividades del gremio se anotan como evento oficial, no a nombre de una persona. `reserva.sin_cargo` pasa a `evento_oficial` e `id_cliente` admite NULL (DER v8): un evento oficial no tiene cliente, no se cobra, no lleva seña y lleva el nombre de la actividad en `tipo_evento` (casos RES-28 a RES-31). |
| RN22 (era C17) | 29/11/2026 | Emiliano Lopez, desde el complejo | Para dar un turno fijo no tiene que haber ninguna semana ya reservada. Nada que cambiar: el turno no se crea y la respuesta dice con qué reservas choca, para buscar otro horario (caso TUR-07). |
| A2 | 29/11/2026 | Emiliano Lopez, desde el complejo, y el grupo | La atención por WhatsApp sigue en pie. El grupo decidió dejar para una versión futura la funcionalidad del entregable 5 (el asistente que responde consultas y deriva a una persona): por ahora la atención la hace una persona, por fuera del sistema. |
| RN11 | 01/12/2026 | La cátedra, en la presentación | Un cliente no se borra: tiene un estado activo o inactivo (booleano), su fecha de alta y el usuario responsable del alta (DER v9). Se lo da de baja si no tiene reservas por delante; dado de baja, no se le registran reservas ni turnos fijos (lo frenan la API y dos triggers de la base), y se lo puede volver a dar de alta (casos CLI-11 a CLI-18). |
| RN17 | 01/12/2026 | La cátedra, en la presentación | La decoración es un sí o no: `reserva.lleva_decoracion` (DER v9). Si es sí, hace falta el día y la hora de ingreso (casos ARM-01 y ARM-05 a ARM-07). |
| RN28 | 01/12/2026 | La cátedra, en la presentación | El armado se elige de listas, como un enumerado: cuántas mesas (C20) y cuántas sillas por mesa, hasta 12. Columnas `cantidad_mesas` y `sillas_por_mesa` (DER v9); `detalle_armado` queda para lo que no entra en las listas (casos ARM-01 a ARM-04). |
| RN29 | 01/12/2026 | La cátedra, en la presentación | Se tiene que poder recuperar la clave olvidada. Llega un código de 6 números al email del empleado (`empleado.email`, tabla `recuperacion_clave`); si no tiene email, el administrador le pone una clave temporal, que hay que cambiar al entrar (`usuario.debe_cambiar_clave`). Casos REC-01 a REC-12, USU-10 y USU-29 a USU-31. |
| RN30 | 01/12/2026 | El grupo, a pedido de la cátedra («que no le encuentren la vuelta») | Después de 5 claves incorrectas seguidas, el usuario queda bloqueado 15 minutos (`usuario.intentos_fallidos` y `bloqueado_hasta`). El administrador lo puede destrabar poniéndole una clave temporal. Casos BLO-01 a BLO-10. |
| RN31 | 01/12/2026 | La cátedra, en la presentación | Cada alta, cambio y baja queda en un historial con quién lo hizo, cuándo, los valores de antes y de después y el motivo, para que nadie pueda, por ejemplo, bajar un precio, cobrar y volver a subirlo sin que se vea. Tabla `historial_cambio`, que la base no deja modificar ni borrar (DER v9). Casos HIS-01 a HIS-10. |
| RNF09 | 01/12/2026 | La cátedra, en la presentación | Los campos numéricos (DNI, teléfono, montos) no aceptan texto, y los de texto no aceptan caracteres que no van. Se controla en la pantalla, en la API y en la base (casos VAL-01 a VAL-15 y R39 a R53). |

## Descartados

Quedaron sin efecto por lo que confirmó el complejo. Los códigos no se reutilizan.

| Código | Qué decía | Por qué se descartó | Fecha |
| --- | --- | --- | --- |
| RN18 | Una reserva cargada por el cliente desde el sitio web queda pendiente hasta que se registra la seña. | No hay sitio web. Que una reserva que lleva seña nace pendiente lo sigue diciendo RN05. | 20/11/2026 |
| S7 | Los perfiles son escalonados: cada uno hereda los permisos de los de menor jerarquía. | En la v5 se quitaron los perfiles. Volvieron en la v7 (RN19), pero sin jerarquía: cada perfil tiene los permisos que se le asignan. | 20/11/2026 |
| RN13 | El gremio bloquea fechas para sus actividades propias. | El gremio habla con el encargado del complejo y ve si hay disponibilidad: sus actividades se anotan como cualquier reserva. | 23/11/2026 |
| S5 | No hay turnos fijos semanales: las canchas se reservan igual que los demás espacios. | Suele haber turnos fijos: pasaron a ser la regla RN22. | 23/11/2026 |
| C2 | La seña nunca supera el total: en una cancha de $20.000 la seña es $20.000. | Las canchas no llevan seña (RN20). El tope del total sigue en `CalcularSenia` por si algún otro espacio costara menos que la seña mínima. | 23/11/2026 |
| C4 | El precio queda fijo cuando se registra la reserva. | El precio sigue la tarifa hasta que se paga todo (RN21). | 23/11/2026 |
| C11 | Una fracción de hora de cancha se cobra en proporción: una hora y media cuesta 1,5 veces la tarifa. | No se reserva una hora y media: las canchas van siempre por horas enteras (RN23). | 25/11/2026 |
| A3 | No hay login: el sistema lo usa una sola persona de la administración, en una computadora. | La cátedra pidió que quien usa el sistema entre con su usuario y su clave (RN25). | 25/11/2026 |
| A1 | El sistema se demuestra con la API: Swagger y las pruebas automáticas. No hay pantallas. | Se hicieron las pantallas para presentar el sistema funcionando (`frontend/`). | 29/11/2026 |
