-- =====================================================================
--  restricciones.sql — pruebas de las restricciones de la base (MAN-02)
--
--  Intenta guardar, cambiar o borrar 67 cosas que la base NO debe
--  permitir y muestra una tabla con el resultado de cada intento. La
--  prueba sale bien si los 67 casos dicen "OK: rechazado".
--
--  Cómo correrlo, con la base recién creada:
--    Workbench:  File > Open SQL Script, y el rayo.
--    Consola:    mysql -u root -p -e "source tests/restricciones.sql"
--
--  No deja nada guardado: los intentos van adentro de una transacción que
--  termina en ROLLBACK. Igual hay que recrear la base antes de las otras
--  pruebas, porque los intentos fallidos hacen avanzar los id automáticos.
-- =====================================================================
SET NAMES utf8mb4;
USE atep_reservas;

DROP PROCEDURE IF EXISTS anotar_caso;
DROP PROCEDURE IF EXISTS probar_restricciones;
DROP TEMPORARY TABLE IF EXISTS resultado_restricciones;

-- Tabla temporal para ir anotando los resultados. Es de tipo MEMORY para que
-- el ROLLBACK del final no borre también lo anotado.
CREATE TEMPORARY TABLE resultado_restricciones (
  caso         CHAR(3)      NOT NULL,
  prueba       VARCHAR(90)  NOT NULL,
  resultado    VARCHAR(30)  NOT NULL,
  error_mysql  INT          NULL
) ENGINE = MEMORY;

DELIMITER //

-- Anota cómo terminó el último intento. @error tiene el número de error de
-- MySQL, o NULL si la base aceptó la sentencia (que es lo que no debe pasar).
CREATE PROCEDURE anotar_caso(IN p_caso CHAR(3), IN p_prueba VARCHAR(90))
BEGIN
  INSERT INTO resultado_restricciones
  VALUES (p_caso, p_prueba, IF(@error IS NULL, 'FALLA: la base lo aceptó', 'OK: rechazado'), @error);
  SET @error = NULL;
END //

CREATE PROCEDURE probar_restricciones()
BEGIN
  -- Cuando una sentencia da error, se guarda su número en @error y se sigue con la siguiente.
  DECLARE CONTINUE HANDLER FOR SQLEXCEPTION
    GET DIAGNOSTICS CONDITION 1 @error = MYSQL_ERRNO;
  -- Un valor que no está en un ENUM da el error 1265, que MySQL clasifica como advertencia
  -- (SQLSTATE 01000) aunque frene la sentencia: SQLEXCEPTION no lo atrapa.
  DECLARE CONTINUE HANDLER FOR 1265
    GET DIAGNOSTICS CONDITION 1 @error = MYSQL_ERRNO;

  START TRANSACTION;

  -- Los casos de cliente usan datos válidos salvo el que se quiere probar: un teléfono de solo
  -- números y el usuario 1 como responsable del alta (DER v9).
  SET @error = NULL;

  INSERT INTO cliente (dni, nombre, apellido, telefono, id_usuario_alta) VALUES ('30111222', 'X', 'Y', '3815550000', 1);
  CALL anotar_caso('R01', 'DNI repetido (uq_cliente_dni)');

  -- DER v9: la clave foránea del domicilio pasó al domicilio (id_cliente o id_empleado).
  INSERT INTO domicilio (tipo_titular, id_cliente, calle, numero, localidad) VALUES ('Cliente', 1, 'Otra calle', '1', 'Tucuman');
  CALL anotar_caso('R02', 'Un segundo domicilio para el mismo cliente, S6 (uq_domicilio_cliente)');

  INSERT INTO domicilio (tipo_titular, id_cliente, calle, numero, localidad) VALUES ('Cliente', 999, 'Otra calle', '1', 'Tucuman');
  CALL anotar_caso('R03', 'El domicilio de un cliente que no existe (fk_domicilio_cliente)');

  INSERT INTO cliente (dni, nombre, apellido, telefono, es_afiliado, id_usuario_alta) VALUES ('40111222', 'X', 'Y', '3815550000', TRUE, 1);
  CALL anotar_caso('R04', 'Afiliado sin número de afiliado, RN08 (ck_cliente_afiliado)');

  INSERT INTO cliente (dni, nombre, apellido, telefono, id_usuario_alta) VALUES ('12AB34', 'X', 'Y', '3815550000', 1);
  CALL anotar_caso('R05', 'DNI con letras (ck_cliente_dni)');

  -- R06, R07 y R08 probaban perfiles, permisos y usuarios del DER v4, que se quitaron en la v5.
  -- Los códigos no se reutilizan, para que cada caso se siga pudiendo rastrear: los usuarios y
  -- perfiles que volvieron en la v7 se prueban de R25 en adelante.

  INSERT INTO tarifa (id_espacio, id_usuario_registro, condicion, monto, fecha_desde)
  VALUES (1, 1, 'Afiliado', 1000, '2026-11-01');
  CALL anotar_caso('R09', 'Segunda tarifa vigente del mismo espacio y condición, RN27 (uq_tarifa_vigente)');

  -- Con su seña mínima: si no, la frenaría ck_espacio_senia antes de llegar al UNIQUE.
  INSERT INTO espacio (nombre, tipo, capacidad, senia_minima) VALUES ('Salon principal', 'Salon', 10, 1000);
  CALL anotar_caso('R10', 'Nombre de espacio repetido, aunque no lleve tilde (uq_espacio_nombre)');

  INSERT INTO espacio (nombre, tipo, capacidad) VALUES ('Pileta', 'Pileta', 10);
  CALL anotar_caso('R11', 'Tipo de espacio que no existe (ck_espacio_tipo)');

  INSERT INTO reserva (id_cliente, id_usuario_registro, fecha_hora_inicio, fecha_hora_fin, monto_total)
  VALUES (1, 1, '2027-01-01 22:00:00', '2027-01-01 20:00:00', 0);
  CALL anotar_caso('R12', 'Reserva que termina antes de empezar (ck_reserva_horario)');

  INSERT INTO reserva (id_cliente, id_usuario_registro, fecha_hora_inicio, fecha_hora_fin, monto_total, estado)
  VALUES (1, 1, '2027-01-01 20:00:00', '2027-01-01 22:00:00', 0, 'Borrada');
  CALL anotar_caso('R13', 'Estado de reserva que no existe (ck_reserva_estado)');

  INSERT INTO reserva_espacio (id_reserva, id_espacio) VALUES (1, 1);
  CALL anotar_caso('R14', 'El mismo espacio dos veces en una reserva (uq_reserva_espacio)');

  INSERT INTO detalle_pago (id_pago, id_tipo_pago, monto) VALUES (1, 1, 0);
  CALL anotar_caso('R15', 'Detalle de pago con monto cero (ck_dp_monto)');

  INSERT INTO detalle_pago (id_pago, id_tipo_pago, monto) VALUES (1, 99, 10);
  CALL anotar_caso('R16', 'Detalle de pago con un medio que no existe (fk_dp_tipo_pago)');

  DELETE FROM cliente WHERE id_cliente = 1;
  CALL anotar_caso('R17', 'Borrar un cliente: se da de baja, RN11 (fk_reserva_cliente)');

  DELETE FROM reserva WHERE id_reserva = 1;
  CALL anotar_caso('R18', 'Borrar una reserva que tiene pagos (fk_pago_reserva)');

  -- R19 probaba borrar un perfil del DER v4; el de la v7 es R29.

  DELETE FROM tipo_pago WHERE id_tipo_pago = 2;
  CALL anotar_caso('R20', 'Borrar un medio de pago que ya se usó (fk_dp_tipo_pago)');

  -- Un turno fijo válido con su primera semana, para los casos de turnos fijos (DER v6).
  INSERT INTO turno_fijo (id_cliente, id_espacio, id_usuario_registro, primer_inicio, primer_fin)
  VALUES (2, 5, 1, '2027-05-04 21:00:00', '2027-05-04 22:00:00');
  SET @turno = LAST_INSERT_ID();
  INSERT INTO reserva (id_cliente, id_usuario_registro, id_turno_fijo, fecha_hora_inicio, fecha_hora_fin, monto_total, estado)
  VALUES (2, 1, @turno, '2027-05-04 21:00:00', '2027-05-04 22:00:00', 50000, 'Confirmada');
  SET @error = NULL;

  INSERT INTO turno_fijo (id_cliente, id_espacio, id_usuario_registro, primer_inicio, primer_fin)
  VALUES (2, 5, 1, '2027-05-04 22:00:00', '2027-05-04 21:00:00');
  CALL anotar_caso('R21', 'Turno fijo que termina antes de empezar (ck_turno_fijo_horario)');

  INSERT INTO turno_fijo (id_cliente, id_espacio, id_usuario_registro, primer_inicio, primer_fin)
  VALUES (2, 5, 1, '2027-05-04 21:00:00', '2027-05-04 22:30:00');
  CALL anotar_caso('R22', 'Turno fijo de una hora y media, RN23 (ck_turno_fijo_horas)');

  INSERT INTO reserva (id_cliente, id_usuario_registro, id_turno_fijo, fecha_hora_inicio, fecha_hora_fin, monto_total, estado)
  VALUES (2, 1, @turno, '2027-05-04 21:00:00', '2027-05-04 22:00:00', 50000, 'Confirmada');
  CALL anotar_caso('R23', 'Dos reservas del mismo turno fijo en la misma semana (uq_reserva_turno_semana)');

  -- R24 probaba una reserva sin cargo con monto (DER v6 y v7). Desde la v8 es un evento oficial,
  -- que tampoco se cobra.
  INSERT INTO reserva (id_usuario_registro, fecha_hora_inicio, fecha_hora_fin, tipo_evento, monto_total, evento_oficial)
  VALUES (1, '2027-05-05 18:00:00', '2027-05-05 22:00:00', 'Asamblea', 1000, TRUE);
  CALL anotar_caso('R24', 'Evento oficial con monto, RN24 (ck_reserva_evento_oficial)');

  -- Un empleado válido sin usuario, para los casos de usuarios (DER v7).
  INSERT INTO empleado (dni, nombre, apellido, cargo) VALUES ('29000111', 'X', 'Y', 'Prueba');
  SET @emp = LAST_INSERT_ID();
  SET @error = NULL;

  INSERT INTO usuario (id_empleado, id_perfil, nombre_usuario, clave_hash) VALUES (@emp, 2, 'admin', 'x');
  CALL anotar_caso('R25', 'Nombre de usuario repetido (uq_usuario_nombre)');

  INSERT INTO usuario (id_empleado, id_perfil, nombre_usuario, clave_hash) VALUES (1, 2, 'otro', 'x');
  CALL anotar_caso('R26', 'Segundo usuario para el mismo empleado (uq_usuario_empleado)');

  INSERT INTO usuario (id_empleado, id_perfil, nombre_usuario, clave_hash) VALUES (999, 2, 'otro', 'x');
  CALL anotar_caso('R27', 'Usuario de un empleado que no existe (fk_usuario_empleado)');

  INSERT INTO perfil_permiso (id_perfil, id_permiso) VALUES (1, 1);
  CALL anotar_caso('R28', 'El mismo permiso dos veces en un perfil (pk_perfil_permiso)');

  DELETE FROM perfil WHERE id_perfil = 2;
  CALL anotar_caso('R29', 'Borrar un perfil que tiene usuarios (fk_usuario_perfil)');

  DELETE FROM usuario WHERE id_usuario = 2;
  CALL anotar_caso('R30', 'Borrar un usuario que registró reservas, RN26 (fk_reserva_usuario)');

  INSERT INTO tarifa (id_espacio, id_usuario_registro, condicion, monto, fecha_desde, fecha_hasta)
  VALUES (1, 1, 'Afiliado', 1000, '2026-10-01', '2026-09-01');
  CALL anotar_caso('R31', 'Tarifa que termina antes de empezar, RN27 (ck_tarifa_vigencia)');

  INSERT INTO empleado (dni, nombre, apellido, cargo) VALUES ('28444555', 'X', 'Y', 'Prueba');
  CALL anotar_caso('R32', 'DNI de empleado repetido (uq_empleado_dni)');

  INSERT INTO reserva (id_cliente, id_usuario_registro, fecha_hora_inicio, fecha_hora_fin, monto_total)
  VALUES (1, 999, '2027-05-06 18:00:00', '2027-05-06 22:00:00', 1000);
  CALL anotar_caso('R33', 'Reserva registrada por un usuario que no existe, RN25 (fk_reserva_usuario)');

  -- DER v8 (respuestas del complejo del 29/11/2026).
  INSERT INTO espacio (nombre, tipo, capacidad, senia_minima) VALUES ('Quincho de prueba', 'Quincho', 20, NULL);
  CALL anotar_caso('R34', 'Quincho sin seña mínima, RN15 (ck_espacio_senia)');

  INSERT INTO espacio (nombre, tipo, capacidad, senia_minima) VALUES ('Cancha de prueba', 'Cancha', 10, 5000);
  CALL anotar_caso('R35', 'Cancha con seña mínima, RN20 (ck_espacio_senia)');

  INSERT INTO reserva (id_usuario_registro, fecha_hora_inicio, fecha_hora_fin, monto_total)
  VALUES (1, '2027-05-07 18:00:00', '2027-05-07 22:00:00', 1000);
  CALL anotar_caso('R36', 'Reserva sin cliente que no es evento oficial (ck_reserva_evento_oficial)');

  INSERT INTO reserva (id_cliente, id_usuario_registro, fecha_hora_inicio, fecha_hora_fin, tipo_evento, monto_total, evento_oficial)
  VALUES (1, 1, '2027-05-08 18:00:00', '2027-05-08 22:00:00', 'Asamblea', 0, TRUE);
  CALL anotar_caso('R37', 'Evento oficial a nombre de un cliente, RN24 (ck_reserva_evento_oficial)');

  INSERT INTO reserva (id_usuario_registro, fecha_hora_inicio, fecha_hora_fin, monto_total, evento_oficial)
  VALUES (1, '2027-05-09 18:00:00', '2027-05-09 22:00:00', 0, TRUE);
  CALL anotar_caso('R38', 'Evento oficial sin el nombre de la actividad, RN24 (ck_reserva_evento_oficial)');

  -- DER v9 (correcciones de la cátedra del 01/12/2026).
  -- Domicilio: el campo enumerado dice de quién es, y tiene que coincidir con el id cargado.
  INSERT INTO domicilio (tipo_titular, id_empleado, calle, numero, localidad) VALUES ('Cliente', @emp, 'Otra calle', '1', 'Tucuman');
  CALL anotar_caso('R39', 'Domicilio de tipo Cliente con el id de un empleado (ck_domicilio_titular)');

  INSERT INTO domicilio (tipo_titular, id_cliente, id_empleado, calle, numero, localidad) VALUES ('Empleado', 2, @emp, 'Otra calle', '1', 'Tucuman');
  CALL anotar_caso('R40', 'Domicilio de un cliente y de un empleado a la vez (ck_domicilio_titular)');

  INSERT INTO domicilio (tipo_titular, id_empleado, calle, numero, localidad) VALUES ('Proveedor', @emp, 'Otra calle', '1', 'Tucuman');
  CALL anotar_caso('R41', 'Tipo de titular que no está en el enumerado');

  INSERT INTO domicilio (tipo_titular, id_empleado, calle, numero, localidad) VALUES ('Empleado', @emp, 'Otra calle', 'mil', 'Tucuman');
  CALL anotar_caso('R42', 'Número de puerta con letras (ck_domicilio_numero)');

  -- Campos numéricos y de letras.
  INSERT INTO cliente (dni, nombre, apellido, telefono, id_usuario_alta) VALUES ('40111222', 'X', 'Y', '381-555-abc', 1);
  CALL anotar_caso('R43', 'Teléfono de cliente con letras y guiones (ck_cliente_telefono)');

  INSERT INTO cliente (dni, nombre, apellido, telefono, id_usuario_alta) VALUES ('40111222', 'Juan2', 'Y', '3815550000', 1);
  CALL anotar_caso('R44', 'Nombre de cliente con números (ck_cliente_nombre)');

  INSERT INTO empleado (dni, nombre, apellido, telefono, cargo) VALUES ('29000222', 'X', 'Y', '381 555 0000', 'Prueba');
  CALL anotar_caso('R45', 'Teléfono de empleado con espacios (ck_empleado_telefono)');

  INSERT INTO empleado (dni, nombre, apellido, email, cargo) VALUES ('29000222', 'X', 'Y', 'x.ejemplo.com', 'Prueba');
  CALL anotar_caso('R46', 'Email de empleado sin arroba (ck_empleado_email)');

  INSERT INTO usuario (id_empleado, id_perfil, nombre_usuario, clave_hash) VALUES (@emp, 2, 'mi usuario', 'x');
  CALL anotar_caso('R47', 'Nombre de usuario con espacios (ck_usuario_nombre)');

  -- Armado del salón (RN28) y decoración (RN17).
  INSERT INTO reserva (id_cliente, id_usuario_registro, fecha_hora_inicio, fecha_hora_fin, monto_total, cantidad_mesas, sillas_por_mesa)
  VALUES (1, 1, '2027-05-10 20:00:00', '2027-05-10 23:00:00', 1000, 5, 13);
  CALL anotar_caso('R48', 'Trece sillas por mesa, RN28 (ck_reserva_sillas)');

  INSERT INTO reserva (id_cliente, id_usuario_registro, fecha_hora_inicio, fecha_hora_fin, monto_total, cantidad_mesas)
  VALUES (1, 1, '2027-05-10 20:00:00', '2027-05-10 23:00:00', 1000, 5);
  CALL anotar_caso('R49', 'Mesas sin decir cuántas sillas llevan (ck_reserva_armado)');

  INSERT INTO reserva (id_cliente, id_usuario_registro, fecha_hora_inicio, fecha_hora_fin, monto_total, lleva_decoracion)
  VALUES (1, 1, '2027-05-10 20:00:00', '2027-05-10 23:00:00', 1000, TRUE);
  CALL anotar_caso('R50', 'Decoración sin hora de ingreso, RN17 (ck_reserva_lleva_decoracion)');

  INSERT INTO reserva (id_cliente, id_usuario_registro, fecha_hora_inicio, fecha_hora_fin, monto_total, ingreso_decoracion)
  VALUES (1, 1, '2027-05-10 20:00:00', '2027-05-10 23:00:00', 1000, '2027-05-10 15:00:00');
  CALL anotar_caso('R51', 'Hora de ingreso sin decoración, RN17 (ck_reserva_lleva_decoracion)');

  -- Pagos (RN32): el ticket no se repite, y un pago no se modifica ni se borra.
  INSERT INTO pago (id_reserva, id_usuario_registro, nro_ticket, concepto) VALUES (1, 1, '0001-00001234', 'Saldo');
  CALL anotar_caso('R52', 'Ticket ya usado en otro pago, RN32 (uq_pago_ticket)');

  INSERT INTO pago (id_reserva, id_usuario_registro, nro_ticket, concepto) VALUES (1, 1, 'A-55', 'Saldo');
  CALL anotar_caso('R53', 'Ticket con letras (ck_pago_ticket)');

  UPDATE pago SET concepto = 'Saldo' WHERE id_pago = 1;
  CALL anotar_caso('R54', 'Modificar un pago registrado, RN32 (trg_pago_sin_modificar)');

  DELETE FROM pago WHERE id_pago = 1;
  CALL anotar_caso('R55', 'Borrar un pago registrado, RN32 (trg_pago_sin_borrar)');

  UPDATE detalle_pago SET monto = 1 WHERE id_detalle_pago = 1;
  CALL anotar_caso('R56', 'Cambiar el monto de un pago, RN32 (trg_detalle_pago_sin_modificar)');

  -- Historial de cambios (RN31): solo crece.
  UPDATE historial_cambio SET id_usuario = 1 WHERE id_historial = 1;
  CALL anotar_caso('R57', 'Cambiar quién hizo algo en el historial, RN31 (trg_historial_sin_modificar)');

  DELETE FROM historial_cambio WHERE id_historial = 1;
  CALL anotar_caso('R58', 'Borrar una fila del historial, RN31 (trg_historial_sin_borrar)');

  INSERT INTO recuperacion_clave (id_usuario, codigo_hash, vence, intentos) VALUES (1, 'x', '2099-01-01 00:00:00', 6);
  CALL anotar_caso('R59', 'Código de recuperación con más de 5 intentos, RN29 (ck_recuperacion_intentos)');

  -- Los sí/no (09/12/2026). MySQL guarda BOOLEAN como un número (TINYINT), así que sin su CHECK
  -- aceptaría un 2, por ejemplo de alguien que piensa «1 = activo, 2 = inactivo».
  UPDATE cliente SET activo = 2 WHERE id_cliente = 1;
  CALL anotar_caso('R62', 'Cliente con activo = 2: un sí/no solo vale 0 o 1 (ck_cliente_activo_bool)');

  UPDATE cliente SET es_afiliado = 2 WHERE id_cliente = 1;
  CALL anotar_caso('R63', 'Cliente con es_afiliado = 2 (ck_cliente_es_afiliado_bool)');

  UPDATE empleado SET activo = 2 WHERE id_empleado = 1;
  CALL anotar_caso('R64', 'Empleado con activo = 2 (ck_empleado_activo_bool)');

  UPDATE usuario SET activo = 2 WHERE id_usuario = 2;
  CALL anotar_caso('R65', 'Usuario con activo = 2 (ck_usuario_activo_bool)');

  UPDATE usuario SET debe_cambiar_clave = 2 WHERE id_usuario = 2;
  CALL anotar_caso('R66', 'Usuario con debe_cambiar_clave = 2 (ck_usuario_debe_cambiar_clave_bool)');

  UPDATE espacio SET habilitado = 2 WHERE id_espacio = 1;
  CALL anotar_caso('R67', 'Espacio con habilitado = 2 (ck_espacio_habilitado_bool)');

  UPDATE tipo_pago SET activo = 2 WHERE id_tipo_pago = 1;
  CALL anotar_caso('R68', 'Medio de pago con activo = 2 (ck_tipo_pago_activo_bool)');

  UPDATE reserva SET lleva_decoracion = 2 WHERE id_reserva = 1;
  CALL anotar_caso('R69', 'Reserva con lleva_decoracion = 2 (ck_reserva_lleva_decoracion_bool)');

  UPDATE reserva SET evento_oficial = 2 WHERE id_reserva = 1;
  CALL anotar_caso('R70', 'Reserva con evento_oficial = 2 (ck_reserva_evento_oficial_bool)');

  INSERT INTO recuperacion_clave (id_usuario, codigo_hash, vence, usado) VALUES (1, 'x', '2099-01-01 00:00:00', 2);
  CALL anotar_caso('R71', 'Código de recuperación con usado = 2 (ck_recuperacion_usado_bool)');

  -- Cliente dado de baja (RN11). Va al final, porque deja de baja al cliente 2.
  UPDATE cliente SET activo = FALSE WHERE id_cliente = 2;
  SET @error = NULL;

  INSERT INTO reserva (id_cliente, id_usuario_registro, fecha_hora_inicio, fecha_hora_fin, monto_total)
  VALUES (2, 1, '2027-05-11 20:00:00', '2027-05-11 23:00:00', 1000);
  CALL anotar_caso('R60', 'Reserva para un cliente dado de baja, RN11 (trg_reserva_cliente_activo)');

  INSERT INTO turno_fijo (id_cliente, id_espacio, id_usuario_registro, primer_inicio, primer_fin)
  VALUES (2, 6, 1, '2027-05-11 21:00:00', '2027-05-11 22:00:00');
  CALL anotar_caso('R61', 'Turno fijo para un cliente dado de baja, RN11 (trg_turno_fijo_cliente_activo)');

  ROLLBACK;
END //

DELIMITER ;

CALL probar_restricciones();

SELECT caso, prueba, resultado, error_mysql FROM resultado_restricciones;
SELECT CONCAT(SUM(resultado LIKE 'OK%'), ' de ', COUNT(*), ' casos rechazados por la base') AS resumen
FROM resultado_restricciones;

DROP PROCEDURE probar_restricciones;
DROP PROCEDURE anotar_caso;
DROP TEMPORARY TABLE resultado_restricciones;
