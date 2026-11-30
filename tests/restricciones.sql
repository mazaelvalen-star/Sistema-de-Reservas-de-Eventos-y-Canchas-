-- =====================================================================
--  restricciones.sql — pruebas de las restricciones de la base (MAN-02)
--
--  Intenta guardar o borrar 34 cosas que la base NO debe permitir y
--  muestra una tabla con el resultado de cada intento. La prueba sale
--  bien si los 34 casos dicen "OK: rechazado".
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

  START TRANSACTION;

  -- Un domicilio válido, para que los casos de cliente fallen solo por lo que se quiere probar.
  INSERT INTO domicilio (calle, numero, localidad) VALUES ('Calle de prueba', '1', 'Tucuman');
  SET @dom = LAST_INSERT_ID();
  SET @error = NULL;

  INSERT INTO cliente (id_domicilio, dni, nombre, apellido, telefono) VALUES (@dom, '30111222', 'X', 'Y', '1');
  CALL anotar_caso('R01', 'DNI repetido (uq_cliente_dni)');

  INSERT INTO cliente (id_domicilio, dni, nombre, apellido, telefono) VALUES (1, '40111222', 'X', 'Y', '1');
  CALL anotar_caso('R02', 'El domicilio de otro cliente, S6 (uq_cliente_domicilio)');

  INSERT INTO cliente (id_domicilio, dni, nombre, apellido, telefono) VALUES (999, '40111222', 'X', 'Y', '1');
  CALL anotar_caso('R03', 'Un domicilio que no existe (fk_cliente_domicilio)');

  INSERT INTO cliente (id_domicilio, dni, nombre, apellido, telefono, es_afiliado) VALUES (@dom, '40111222', 'X', 'Y', '1', TRUE);
  CALL anotar_caso('R04', 'Afiliado sin número de afiliado, RN08 (ck_cliente_afiliado)');

  INSERT INTO cliente (id_domicilio, dni, nombre, apellido, telefono) VALUES (@dom, '12AB34', 'X', 'Y', '1');
  CALL anotar_caso('R05', 'DNI con letras (ck_cliente_dni)');

  -- R06, R07 y R08 probaban perfiles, permisos y usuarios del DER v4, que se quitaron en la v5.
  -- Los códigos no se reutilizan, para que cada caso se siga pudiendo rastrear: los usuarios y
  -- perfiles que volvieron en la v7 se prueban de R25 en adelante.

  INSERT INTO tarifa (id_espacio, id_usuario_registro, condicion, monto, fecha_desde)
  VALUES (1, 1, 'Afiliado', 1000, '2026-11-01');
  CALL anotar_caso('R09', 'Segunda tarifa vigente del mismo espacio y condición, RN27 (uq_tarifa_vigente)');

  INSERT INTO espacio (nombre, tipo, capacidad) VALUES ('Salon principal', 'Salon', 10);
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
  CALL anotar_caso('R17', 'Borrar un cliente que tiene reservas, RN11 (fk_reserva_cliente)');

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
  INSERT INTO domicilio (calle, numero, localidad) VALUES ('Otra calle de prueba', '2', 'Tucuman');
  INSERT INTO empleado (id_domicilio, dni, nombre, apellido, cargo) VALUES (LAST_INSERT_ID(), '29000111', 'X', 'Y', 'Prueba');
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

  INSERT INTO empleado (id_domicilio, dni, nombre, apellido, cargo) VALUES (@dom, '28444555', 'X', 'Y', 'Prueba');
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
