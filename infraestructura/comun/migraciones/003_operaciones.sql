-- Negocio+ | 003: sesión, usuarios y operaciones transaccionales.
-- Las funciones SECURITY DEFINER se ejecutan como el dueño de la base y por eso
-- SIEMPRE validan el permiso de la sesión antes de hacer cualquier cambio.

-- =============== Sesión y permisos ===============
CREATE FUNCTION usuario_actual() RETURNS INT
LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
    SELECT u.id FROM sesion s JOIN usuario u ON u.id = s.id_usuario
    WHERE s.token_hash = sha256(convert_to(coalesce(current_setting('app.token', true), ''), 'UTF8'))
      AND s.expira_en > LOCALTIMESTAMP AND u.activo
$$;

CREATE FUNCTION tiene_permiso(VARIADIC p_permisos TEXT[]) RETURNS BOOLEAN
LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
    SELECT EXISTS (
        SELECT 1 FROM usuario u JOIN rol_permiso rp ON rp.id_rol = u.id_rol
        WHERE u.id = usuario_actual() AND rp.permiso = ANY (p_permisos))
$$;

CREATE FUNCTION _exigir(VARIADIC p_permisos TEXT[]) RETURNS VOID
LANGUAGE plpgsql STABLE SET search_path = public, pg_temp AS $$
BEGIN
    IF NOT tiene_permiso(VARIADIC p_permisos) THEN
        RAISE EXCEPTION 'No tiene permiso para realizar esta acción.' USING ERRCODE = '42501';
    END IF;
END $$;

CREATE FUNCTION _auditar(p_id INT, p_usuario TEXT, p_accion TEXT, p_tabla TEXT, p_registro TEXT, p_antes JSONB, p_despues JSONB)
RETURNS VOID LANGUAGE sql SET search_path = public, pg_temp AS $$
    INSERT INTO auditoria (id_usuario, usuario, accion, tabla, registro_id, datos_anteriores, datos_nuevos)
    VALUES (p_id, p_usuario, p_accion, p_tabla, p_registro, p_antes, p_despues)
$$;

CREATE FUNCTION _validar_clave(p_clave TEXT) RETURNS VOID LANGUAGE plpgsql AS $$
BEGIN
    IF length(coalesce(p_clave, '')) < 8 THEN
        RAISE EXCEPTION 'La contraseña debe tener al menos 8 caracteres.';
    END IF;
    IF octet_length(p_clave) > 72 THEN
        RAISE EXCEPTION 'La contraseña es demasiado larga (máximo 72 bytes).';
    END IF;
END $$;

CREATE FUNCTION fn_requiere_configuracion() RETURNS BOOLEAN
LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
    SELECT NOT EXISTS (SELECT 1 FROM usuario)
$$;

-- Primer arranque: crea el administrador. Solo funciona mientras no exista ningún usuario.
CREATE FUNCTION fn_configuracion_inicial(p_negocio TEXT, p_username TEXT, p_nombre TEXT, p_clave TEXT) RETURNS VOID
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
BEGIN
    LOCK TABLE usuario IN EXCLUSIVE MODE;
    IF EXISTS (SELECT 1 FROM usuario) THEN
        RAISE EXCEPTION 'El sistema ya fue configurado.';
    END IF;
    PERFORM _validar_clave(p_clave);
    INSERT INTO usuario (username, nombre_completo, clave_hash, id_rol)
    VALUES (btrim(p_username), btrim(p_nombre), crypt(p_clave, gen_salt('bf', 11)), (SELECT id FROM rol WHERE es_sistema));
    UPDATE negocio SET nombre = btrim(p_negocio), actualizado_en = LOCALTIMESTAMP WHERE btrim(p_negocio) <> '';
END $$;

CREATE FUNCTION fn_login(p_username TEXT, p_clave TEXT, p_equipo TEXT)
RETURNS TABLE (estado TEXT, token TEXT, id INT, username TEXT, nombre_completo TEXT, rol TEXT, debe_cambiar_clave BOOLEAN, permisos TEXT[])
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
#variable_conflict use_column
DECLARE u usuario; v_token TEXT; v_estado TEXT;
BEGIN
    SELECT * INTO u FROM usuario x WHERE lower(x.username) = lower(btrim(p_username)) FOR UPDATE;
    IF u.id IS NULL THEN
        PERFORM crypt(p_clave, gen_salt('bf', 11));   -- mismo tiempo de respuesta que un usuario real
        PERFORM _auditar(NULL, left(coalesce(p_username, ''), 80), 'LOGIN FALLIDO', NULL, NULL, NULL, jsonb_build_object('equipo', p_equipo));
        v_estado := 'invalido';
    ELSIF u.bloqueado_hasta > LOCALTIMESTAMP THEN
        PERFORM _auditar(u.id, u.username, 'LOGIN BLOQUEADO', NULL, NULL, NULL, jsonb_build_object('equipo', p_equipo));
        v_estado := 'bloqueado';
    ELSIF NOT u.activo OR u.clave_hash <> crypt(p_clave, u.clave_hash) THEN
        UPDATE usuario x SET
            intentos_fallidos = CASE WHEN u.intentos_fallidos >= 4 THEN 0 ELSE u.intentos_fallidos + 1 END,
            bloqueado_hasta   = CASE WHEN u.intentos_fallidos >= 4 THEN LOCALTIMESTAMP + INTERVAL '15 minutes' END
        WHERE x.id = u.id;
        PERFORM _auditar(u.id, u.username, 'LOGIN FALLIDO', NULL, NULL, NULL, jsonb_build_object('equipo', p_equipo));
        v_estado := 'invalido';
    END IF;
    IF v_estado IS NOT NULL THEN   -- se devuelve (no se lanza) para no revertir el contador de intentos
        RETURN QUERY SELECT v_estado, NULL::TEXT, NULL::INT, NULL::TEXT, NULL::TEXT, NULL::TEXT, NULL::BOOLEAN, NULL::TEXT[];
        RETURN;
    END IF;

    v_token := encode(gen_random_bytes(32), 'hex');
    DELETE FROM sesion s WHERE s.expira_en < LOCALTIMESTAMP;
    INSERT INTO sesion (token_hash, id_usuario, equipo, expira_en)
    VALUES (sha256(convert_to(v_token, 'UTF8')), u.id, p_equipo, LOCALTIMESTAMP + INTERVAL '16 hours');
    UPDATE usuario x SET intentos_fallidos = 0, bloqueado_hasta = NULL, ultimo_acceso = LOCALTIMESTAMP WHERE x.id = u.id;
    PERFORM _auditar(u.id, u.username, 'LOGIN', NULL, NULL, NULL, jsonb_build_object('equipo', p_equipo));
    RETURN QUERY SELECT 'ok'::TEXT, v_token, u.id, u.username, u.nombre_completo, r.nombre, u.debe_cambiar_clave,
        ARRAY(SELECT rp.permiso FROM rol_permiso rp WHERE rp.id_rol = u.id_rol)
        FROM rol r WHERE r.id = u.id_rol;
END $$;

CREATE FUNCTION fn_cerrar_sesion() RETURNS VOID
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
DECLARE v_id INT := usuario_actual();
BEGIN
    IF v_id IS NOT NULL THEN
        PERFORM _auditar(v_id, (SELECT username FROM usuario WHERE id = v_id), 'LOGOUT', NULL, NULL, NULL, NULL);
        DELETE FROM sesion WHERE token_hash = sha256(convert_to(current_setting('app.token', true), 'UTF8'));
    END IF;
END $$;

CREATE FUNCTION fn_cambiar_mi_clave(p_actual TEXT, p_nueva TEXT) RETURNS VOID
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
DECLARE u usuario;
BEGIN
    SELECT * INTO u FROM usuario WHERE id = usuario_actual();
    IF u.id IS NULL THEN RAISE EXCEPTION 'La sesión expiró. Inicie sesión de nuevo.' USING ERRCODE = '42501'; END IF;
    IF u.clave_hash <> crypt(p_actual, u.clave_hash) THEN RAISE EXCEPTION 'La contraseña actual no es correcta.'; END IF;
    IF p_actual = p_nueva THEN RAISE EXCEPTION 'La contraseña nueva debe ser distinta a la actual.'; END IF;
    PERFORM _validar_clave(p_nueva);
    UPDATE usuario SET clave_hash = crypt(p_nueva, gen_salt('bf', 11)), debe_cambiar_clave = FALSE WHERE id = u.id;
    DELETE FROM sesion WHERE id_usuario = u.id
        AND token_hash <> sha256(convert_to(current_setting('app.token', true), 'UTF8'));
    PERFORM _auditar(u.id, u.username, 'CAMBIO DE CLAVE', 'usuario', u.id::TEXT, NULL, NULL);
END $$;

-- =============== Usuarios y roles ===============
-- Nadie puede otorgar (ni administrar a quien tenga) permisos que no posee: evita la escalada de privilegios.
CREATE FUNCTION _exigir_delegable(p_permisos TEXT[]) RETURNS VOID
LANGUAGE plpgsql STABLE SET search_path = public, pg_temp AS $$
BEGIN
    IF EXISTS (SELECT 1 FROM unnest(p_permisos) x WHERE NOT tiene_permiso(x)) THEN
        RAISE EXCEPTION 'No puede administrar permisos que usted no tiene.' USING ERRCODE = '42501';
    END IF;
END $$;

CREATE FUNCTION _permisos_de_rol(p_rol INT) RETURNS TEXT[]
LANGUAGE sql STABLE SET search_path = public, pg_temp AS $$
    SELECT ARRAY(SELECT permiso FROM rol_permiso WHERE id_rol = p_rol)
$$;

CREATE FUNCTION fn_guardar_usuario(p_id INT, p_username TEXT, p_nombre TEXT, p_id_rol INT, p_activo BOOLEAN, p_clave TEXT) RETURNS INT
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
DECLARE v_id INT := p_id; v_rol INT;
BEGIN
    PERFORM _exigir('usuarios.gestionar');
    PERFORM _exigir_delegable(_permisos_de_rol(p_id_rol));
    IF p_id IS NULL THEN
        PERFORM _validar_clave(p_clave);
        INSERT INTO usuario (username, nombre_completo, id_rol, activo, clave_hash, debe_cambiar_clave)
        VALUES (btrim(p_username), btrim(p_nombre), p_id_rol, p_activo, crypt(p_clave, gen_salt('bf', 11)), TRUE)
        RETURNING id INTO v_id;
        RETURN v_id;
    END IF;

    LOCK TABLE usuario IN SHARE ROW EXCLUSIVE MODE;  -- evita quedar sin administrador por cambios simultáneos
    SELECT id_rol INTO v_rol FROM usuario WHERE id = p_id;
    IF v_rol IS NULL THEN RAISE EXCEPTION 'El usuario no existe.'; END IF;
    PERFORM _exigir_delegable(_permisos_de_rol(v_rol));
    UPDATE usuario SET username = btrim(p_username), nombre_completo = btrim(p_nombre), id_rol = p_id_rol, activo = p_activo
    WHERE id = p_id;
    IF coalesce(p_clave, '') <> '' THEN
        PERFORM _validar_clave(p_clave);
        UPDATE usuario SET clave_hash = crypt(p_clave, gen_salt('bf', 11)), debe_cambiar_clave = TRUE,
               intentos_fallidos = 0, bloqueado_hasta = NULL WHERE id = p_id;
        PERFORM _auditar(usuario_actual(), (SELECT username FROM usuario WHERE id = usuario_actual()),
                         'CLAVE RESTABLECIDA', 'usuario', p_id::TEXT, NULL, NULL);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM usuario u JOIN rol r ON r.id = u.id_rol WHERE u.activo AND r.es_sistema) THEN
        RAISE EXCEPTION 'Debe existir al menos un administrador activo.';
    END IF;
    IF NOT p_activo OR (coalesce(p_clave, '') <> '' AND p_id <> usuario_actual()) THEN
        DELETE FROM sesion WHERE id_usuario = p_id;
    END IF;
    RETURN p_id;
END $$;

CREATE FUNCTION fn_guardar_rol(p_id INT, p_nombre TEXT, p_descripcion TEXT, p_permisos TEXT[]) RETURNS INT
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
DECLARE v_id INT := p_id;
BEGIN
    PERFORM _exigir('usuarios.gestionar');
    PERFORM _exigir_delegable(p_permisos);
    IF p_id IS NULL THEN
        INSERT INTO rol (nombre, descripcion) VALUES (btrim(p_nombre), p_descripcion) RETURNING id INTO v_id;
    ELSE
        IF (SELECT es_sistema FROM rol WHERE id = p_id) THEN
            RAISE EXCEPTION 'El rol Administrador no se puede modificar.';
        END IF;
        PERFORM _exigir_delegable(_permisos_de_rol(p_id));
        UPDATE rol SET nombre = btrim(p_nombre), descripcion = p_descripcion WHERE id = p_id;
        IF NOT FOUND THEN RAISE EXCEPTION 'El rol no existe.'; END IF;
        DELETE FROM rol_permiso WHERE id_rol = p_id AND permiso <> ALL (p_permisos);
    END IF;
    INSERT INTO rol_permiso (id_rol, permiso) SELECT v_id, x FROM unnest(p_permisos) x ON CONFLICT DO NOTHING;
    RETURN v_id;
END $$;

CREATE FUNCTION fn_eliminar_rol(p_id INT) RETURNS VOID
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
BEGIN
    PERFORM _exigir('usuarios.gestionar');
    PERFORM _exigir_delegable(_permisos_de_rol(p_id));
    IF (SELECT es_sistema FROM rol WHERE id = p_id) THEN RAISE EXCEPTION 'El rol Administrador no se puede eliminar.'; END IF;
    IF EXISTS (SELECT 1 FROM usuario WHERE id_rol = p_id) THEN RAISE EXCEPTION 'Hay usuarios con este rol; asígneles otro primero.'; END IF;
    DELETE FROM rol WHERE id = p_id;
END $$;

-- =============== Ventas ===============
CREATE FUNCTION _cliente(p_nombre TEXT, p_telefono TEXT, p_ubicacion TEXT) RETURNS INT
LANGUAGE plpgsql SET search_path = public, pg_temp AS $$
DECLARE v_id INT; v_nombre TEXT := coalesce(nullif(btrim(p_nombre), ''), 'Consumidor final');
        v_tel TEXT := nullif(btrim(p_telefono), ''); v_ubi TEXT := nullif(btrim(p_ubicacion), '');
BEGIN
    SELECT id INTO v_id FROM cliente
    WHERE lower(nombre) = lower(v_nombre) AND telefono IS NOT DISTINCT FROM v_tel ORDER BY id LIMIT 1;
    IF v_id IS NULL THEN
        INSERT INTO cliente (nombre, telefono, ubicacion) VALUES (v_nombre, v_tel, v_ubi) RETURNING id INTO v_id;
    ELSIF v_ubi IS NOT NULL THEN
        UPDATE cliente SET ubicacion = v_ubi WHERE id = v_id AND ubicacion IS DISTINCT FROM v_ubi;
    END IF;
    RETURN v_id;
END $$;

-- Inserta una línea de factura, descuenta existencias y acumula los totales.
CREATE FUNCTION _linea_factura(p_factura INT, p_producto INT, p_cantidad INT, p_precio NUMERIC, p_iva NUMERIC, p_desc NUMERIC) RETURNS VOID
LANGUAGE plpgsql SET search_path = public, pg_temp AS $$
DECLARE pr producto; v_base NUMERIC; v_desc NUMERIC; v_iva NUMERIC;
BEGIN
    SELECT * INTO pr FROM producto WHERE id = p_producto FOR UPDATE;
    IF pr.id IS NULL THEN RAISE EXCEPTION 'El producto % no existe.', p_producto; END IF;
    IF p_cantidad IS NULL OR p_cantidad <= 0 THEN RAISE EXCEPTION 'La cantidad de "%" debe ser mayor a 0.', pr.nombre; END IF;
    IF pr.stock < p_cantidad THEN
        RAISE EXCEPTION 'Stock insuficiente de "%": hay % y se solicitan %.', pr.nombre, pr.stock, p_cantidad;
    END IF;
    v_base := round(p_precio * p_cantidad, 2);
    v_desc := round(v_base * p_desc / 100, 2);
    v_iva  := round((v_base - v_desc) * p_iva / 100, 2);
    INSERT INTO factura_detalle (id_factura, id_producto, cantidad, precio_unitario, costo_unitario, iva, descuento, subtotal)
    VALUES (p_factura, pr.id, p_cantidad, p_precio, pr.precio_inventario, p_iva, p_desc, v_base - v_desc + v_iva);
    UPDATE producto SET stock = stock - p_cantidad WHERE id = pr.id;
    UPDATE factura SET subtotal = subtotal + v_base, descuento = descuento + v_desc, iva = iva + v_iva,
                       total = total + v_base - v_desc + v_iva WHERE id = p_factura;
END $$;

CREATE FUNCTION fn_registrar_venta(p_cliente TEXT, p_telefono TEXT, p_ubicacion TEXT, p_estado_pago TEXT, p_detalles JSONB) RETURNS INT
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
DECLARE v_id INT; d RECORD;
BEGIN
    PERFORM _exigir('ventas.crear');
    IF coalesce(jsonb_array_length(p_detalles), 0) = 0 THEN RAISE EXCEPTION 'Debe agregar productos al carrito.'; END IF;
    IF p_estado_pago = 'credito' AND (coalesce(btrim(p_cliente), '') = '' OR coalesce(btrim(p_telefono), '') = '') THEN
        RAISE EXCEPTION 'Una venta a crédito requiere nombre y teléfono del cliente.';
    END IF;
    INSERT INTO factura (id_cliente, id_usuario, estado_pago, pagado, fecha_pago)
    VALUES (_cliente(p_cliente, p_telefono, p_ubicacion), usuario_actual(), p_estado_pago, p_estado_pago = 'contado',
            CASE WHEN p_estado_pago = 'contado' THEN LOCALTIMESTAMP END) RETURNING id INTO v_id;
    -- Precio, IVA y descuento salen del inventario, no de la aplicación. El orden por id evita interbloqueos.
    FOR d IN SELECT x.id, x.cantidad, p.precio_venta, p.iva, p.descuento, p.activo
             FROM (SELECT (e->>'id')::INT AS id, sum((e->>'cantidad')::INT)::INT AS cantidad
                   FROM jsonb_array_elements(p_detalles) e GROUP BY 1) x
             LEFT JOIN producto p ON p.id = x.id ORDER BY x.id
    LOOP
        IF d.activo IS NOT TRUE THEN RAISE EXCEPTION 'Uno de los productos ya no está disponible.'; END IF;
        PERFORM _linea_factura(v_id, d.id, d.cantidad, d.precio_venta, d.iva, d.descuento);
    END LOOP;
    RETURN v_id;
END $$;

CREATE FUNCTION fn_registrar_proforma(p_cliente TEXT, p_telefono TEXT, p_ubicacion TEXT, p_detalles JSONB) RETURNS INT
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
DECLARE v_id INT; d RECORD; v_base NUMERIC; v_desc NUMERIC; v_iva NUMERIC;
BEGIN
    PERFORM _exigir('proformas.gestionar');
    IF coalesce(jsonb_array_length(p_detalles), 0) = 0 THEN RAISE EXCEPTION 'Debe agregar productos al carrito.'; END IF;
    INSERT INTO proforma (id_cliente, id_usuario)
    VALUES (_cliente(p_cliente, p_telefono, p_ubicacion), usuario_actual()) RETURNING id INTO v_id;
    FOR d IN SELECT x.id, x.cantidad, p.precio_venta, p.iva, p.descuento, p.activo
             FROM (SELECT (e->>'id')::INT AS id, sum((e->>'cantidad')::INT)::INT AS cantidad
                   FROM jsonb_array_elements(p_detalles) e GROUP BY 1) x
             LEFT JOIN producto p ON p.id = x.id ORDER BY x.id
    LOOP
        IF d.activo IS NOT TRUE THEN RAISE EXCEPTION 'Uno de los productos ya no está disponible.'; END IF;
        v_base := round(d.precio_venta * d.cantidad, 2);
        v_desc := round(v_base * d.descuento / 100, 2);
        v_iva  := round((v_base - v_desc) * d.iva / 100, 2);
        INSERT INTO proforma_detalle (id_proforma, id_producto, cantidad, precio_unitario, iva, descuento, subtotal)
        VALUES (v_id, d.id, d.cantidad, d.precio_venta, d.iva, d.descuento, v_base - v_desc + v_iva);
        UPDATE proforma SET subtotal = subtotal + v_base, descuento = descuento + v_desc, iva = iva + v_iva,
                            total = total + v_base - v_desc + v_iva WHERE id = v_id;
    END LOOP;
    RETURN v_id;
END $$;

-- Convierte la proforma en factura respetando los precios cotizados.
CREATE FUNCTION fn_completar_proforma(p_id INT, p_estado_pago TEXT) RETURNS INT
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
DECLARE pf proforma; v_id INT; d RECORD;
BEGIN
    PERFORM _exigir('ventas.crear');
    SELECT * INTO pf FROM proforma WHERE id = p_id FOR UPDATE;
    IF pf.id IS NULL THEN RAISE EXCEPTION 'La proforma no existe.'; END IF;
    IF pf.estado = 'Finalizada' THEN RAISE EXCEPTION 'Esta proforma ya fue convertida en venta.'; END IF;
    IF p_estado_pago = 'credito' AND (SELECT telefono FROM cliente WHERE id = pf.id_cliente) IS NULL THEN
        RAISE EXCEPTION 'Una venta a crédito requiere el teléfono del cliente.';
    END IF;
    INSERT INTO factura (id_cliente, id_proforma, id_usuario, estado_pago, pagado, fecha_pago)
    VALUES (pf.id_cliente, pf.id, usuario_actual(), p_estado_pago, p_estado_pago = 'contado',
            CASE WHEN p_estado_pago = 'contado' THEN LOCALTIMESTAMP END) RETURNING id INTO v_id;
    FOR d IN SELECT * FROM proforma_detalle WHERE id_proforma = p_id ORDER BY id_producto LOOP
        PERFORM _linea_factura(v_id, d.id_producto, d.cantidad, d.precio_unitario, d.iva, d.descuento);
    END LOOP;
    UPDATE proforma SET estado = 'Finalizada' WHERE id = p_id;
    RETURN v_id;
END $$;

CREATE FUNCTION fn_pagar_credito(p_factura INT) RETURNS VOID
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
BEGIN
    PERFORM _exigir('ventas.creditos');
    UPDATE factura SET pagado = TRUE, fecha_pago = LOCALTIMESTAMP WHERE id = p_factura AND NOT pagado;
    IF NOT FOUND THEN RAISE EXCEPTION 'La factura no existe o ya está pagada.'; END IF;
END $$;

-- =============== Pedidos ===============
CREATE FUNCTION fn_recibir_pedido(p_id INT) RETURNS VOID
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
BEGIN
    PERFORM _exigir('pedidos.gestionar');
    UPDATE pedido SET estado = 'recibido', fecha_recibido = LOCALTIMESTAMP WHERE id = p_id AND estado = 'solicitado';
    IF NOT FOUND THEN RAISE EXCEPTION 'El pedido no existe o ya fue recibido.'; END IF;
    UPDATE producto p SET stock = p.stock + d.cantidad
    FROM (SELECT id_producto, sum(cantidad)::INT AS cantidad FROM pedido_detalle WHERE id_pedido = p_id GROUP BY 1) d
    WHERE p.id = d.id_producto;
END $$;

-- =============== Planilla y costos ===============
CREATE FUNCTION fn_aprobar_planilla(p_id INT) RETURNS VOID
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
DECLARE pl planilla; v_costo NUMERIC; v_cat INT;
BEGIN
    PERFORM _exigir('planilla.aprobar');
    SELECT * INTO pl FROM planilla WHERE id = p_id FOR UPDATE;
    IF pl.id IS NULL THEN RAISE EXCEPTION 'La planilla no existe.'; END IF;
    IF pl.estado = 'aprobada' THEN RAISE EXCEPTION 'La planilla ya está aprobada.'; END IF;
    SELECT sum(total_devengado + inss_patronal + inatec) INTO v_costo FROM planilla_detalle WHERE id_planilla = p_id;
    IF coalesce(v_costo, 0) <= 0 THEN RAISE EXCEPTION 'La planilla no tiene montos por pagar.'; END IF;
    UPDATE planilla SET estado = 'aprobada', aprobada_en = LOCALTIMESTAMP, aprobada_por = usuario_actual() WHERE id = p_id;
    SELECT id INTO v_cat FROM categoria_gasto WHERE lower(nombre) = 'planilla';
    IF v_cat IS NULL THEN INSERT INTO categoria_gasto (nombre) VALUES ('Planilla') RETURNING id INTO v_cat; END IF;
    INSERT INTO gasto (fecha, id_categoria, descripcion, monto, metodo_pago, pagado, id_planilla, id_usuario)
    VALUES (pl.periodo_fin, v_cat, format('Planilla %s al %s (salarios + INSS patronal + INATEC)',
            to_char(pl.periodo_inicio, 'DD/MM/YYYY'), to_char(pl.periodo_fin, 'DD/MM/YYYY')),
            v_costo, 'Transferencia', TRUE, p_id, usuario_actual());
END $$;

-- Copia al mes indicado los gastos marcados como recurrentes que aún no existan en él.
CREATE FUNCTION fn_generar_recurrentes(p_mes DATE) RETURNS INT
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
DECLARE v_ini DATE := date_trunc('month', p_mes); v_fin DATE := v_ini + INTERVAL '1 month' - INTERVAL '1 day'; v_n INT;
BEGIN
    PERFORM _exigir('costos.gestionar');
    LOCK TABLE gasto IN SHARE ROW EXCLUSIVE MODE;
    INSERT INTO gasto (fecha, id_categoria, descripcion, monto, id_proveedor, metodo_pago, pagado, id_origen, id_usuario)
    SELECT least(v_ini + (extract(day FROM g.fecha)::INT - 1), v_fin), g.id_categoria, g.descripcion, g.monto,
           g.id_proveedor, g.metodo_pago, FALSE, g.id, usuario_actual()
    FROM gasto g
    WHERE g.recurrente AND g.fecha < v_ini
      AND NOT EXISTS (SELECT 1 FROM gasto h WHERE h.id_origen = g.id AND h.fecha BETWEEN v_ini AND v_fin);
    GET DIAGNOSTICS v_n = ROW_COUNT;
    RETURN v_n;
END $$;
