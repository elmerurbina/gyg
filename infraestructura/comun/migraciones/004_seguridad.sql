-- Negocio+ | 004: auditoría automática y seguridad a nivel de fila (RBAC dentro de la base de datos).

CREATE FUNCTION _trg_auditoria() RETURNS TRIGGER
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
DECLARE
    v_ocultas TEXT[] := ARRAY['clave_hash','intentos_fallidos','bloqueado_hasta','ultimo_acceso','actualizado_en'];
    v_antes JSONB; v_despues JSONB; v_usuario INT := usuario_actual(); v_ref JSONB;
BEGIN
    IF TG_OP <> 'INSERT' THEN v_antes := to_jsonb(OLD) - v_ocultas; END IF;
    IF TG_OP <> 'DELETE' THEN v_despues := to_jsonb(NEW) - v_ocultas; END IF;
    -- Del logo solo se guarda la huella, no la imagen.
    IF v_antes   ->> 'logo' IS NOT NULL THEN v_antes   := jsonb_set(v_antes,   '{logo}', to_jsonb(md5(v_antes   ->> 'logo'))); END IF;
    IF v_despues ->> 'logo' IS NOT NULL THEN v_despues := jsonb_set(v_despues, '{logo}', to_jsonb(md5(v_despues ->> 'logo'))); END IF;
    v_ref := coalesce(v_despues, v_antes);
    IF TG_OP = 'UPDATE' THEN
        IF v_antes = v_despues THEN RETURN NULL; END IF;
        -- Solo se conservan los campos que cambiaron.
        SELECT jsonb_object_agg(a.key, a.value), jsonb_object_agg(a.key, v_ref -> a.key) INTO v_antes, v_despues
        FROM jsonb_each(v_antes) a WHERE a.value IS DISTINCT FROM v_ref -> a.key;
    END IF;
    PERFORM _auditar(v_usuario, coalesce((SELECT username FROM usuario WHERE id = v_usuario), 'sistema'),
        CASE TG_OP WHEN 'INSERT' THEN 'CREAR' WHEN 'UPDATE' THEN 'MODIFICAR' ELSE 'ELIMINAR' END,
        TG_TABLE_NAME, coalesce(v_ref ->> 'id', v_ref ->> 'id_rol'), v_antes, v_despues);
    RETURN NULL;
END $$;

DO $$
DECLARE t TEXT;
BEGIN
    FOREACH t IN ARRAY ARRAY['negocio','tramo_ir','rol','rol_permiso','usuario','categoria','producto','cliente','proforma','factura',
                             'proveedor','pedido','empleado','planilla','planilla_detalle','categoria_gasto','gasto'] LOOP
        EXECUTE format('CREATE TRIGGER trg_auditoria AFTER INSERT OR UPDATE OR DELETE ON %I FOR EACH ROW EXECUTE FUNCTION _trg_auditoria()', t);
    END LOOP;
END $$;

-- La bitácora es inalterable incluso para el dueño de las tablas.
CREATE FUNCTION _trg_inalterable() RETURNS TRIGGER LANGUAGE plpgsql AS $$
BEGIN RAISE EXCEPTION 'La bitácora de auditoría no se puede modificar.'; END $$;
CREATE TRIGGER trg_inalterable BEFORE UPDATE OR DELETE OR TRUNCATE ON auditoria
    FOR EACH STATEMENT EXECUTE FUNCTION _trg_inalterable();

-- tabla | permisos de lectura (basta uno) | permiso de escritura directa (NULL = solo mediante funciones)
DO $$
DECLARE r RECORD; v_esc TEXT;
BEGIN
    FOR r IN SELECT * FROM (VALUES
        ('categoria',        '{inventario.ver,inventario.editar,ventas.crear,graficos.ver}', 'inventario.editar'),
        ('producto',         '{inventario.ver,inventario.editar,ventas.ver,ventas.crear,proformas.gestionar,pedidos.ver,pedidos.gestionar,costos.ver,contabilidad.ver,graficos.ver}', 'inventario.editar'),
        ('cliente',          '{clientes.ver,clientes.editar,ventas.ver,ventas.crear,ventas.creditos,proformas.gestionar,contabilidad.ver,graficos.ver}', 'clientes.editar'),
        ('factura',          '{ventas.ver,ventas.crear,ventas.creditos,clientes.ver,clientes.editar,costos.ver,contabilidad.ver,graficos.ver}', NULL),
        ('factura_detalle',  '{ventas.ver,ventas.crear,costos.ver,contabilidad.ver,graficos.ver}', NULL),
        ('proforma',         '{proformas.gestionar}', NULL),
        ('proforma_detalle', '{proformas.gestionar}', NULL),
        ('proveedor',        '{pedidos.ver,pedidos.gestionar,costos.ver,costos.gestionar}', 'pedidos.gestionar'),
        ('categoria_gasto',  '{costos.ver,costos.gestionar,contabilidad.ver}', 'costos.gestionar'),
        ('empleado',         '{empleados.ver,empleados.gestionar,planilla.ver,planilla.gestionar,planilla.aprobar}', 'empleados.gestionar'),
        ('auditoria',        '{auditoria.ver}', NULL)
    ) v(tabla, lee, escribe) LOOP
        EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', r.tabla);
        EXECUTE format('CREATE POLICY leer ON %I FOR SELECT USING ((SELECT tiene_permiso(VARIADIC %L::TEXT[])))', r.tabla, r.lee);
        IF r.escribe IS NOT NULL THEN
            v_esc := format('(SELECT tiene_permiso(%L))', r.escribe);
            EXECUTE format('CREATE POLICY crear ON %I FOR INSERT WITH CHECK (%s)', r.tabla, v_esc);
            EXECUTE format('CREATE POLICY modificar ON %I FOR UPDATE USING (%s)', r.tabla, v_esc);
            EXECUTE format('CREATE POLICY eliminar ON %I FOR DELETE USING (%s)', r.tabla, v_esc);
        END IF;
    END LOOP;
END $$;

-- Pedidos: se crean como "solicitado"; recibirlos solo es posible con fn_recibir_pedido.
ALTER TABLE pedido ENABLE ROW LEVEL SECURITY;
CREATE POLICY leer  ON pedido FOR SELECT USING ((SELECT tiene_permiso('pedidos.ver','pedidos.gestionar')));
CREATE POLICY crear ON pedido FOR INSERT WITH CHECK ((SELECT tiene_permiso('pedidos.gestionar')) AND estado = 'solicitado');
ALTER TABLE pedido_detalle ENABLE ROW LEVEL SECURITY;
CREATE POLICY leer  ON pedido_detalle FOR SELECT USING ((SELECT tiene_permiso('pedidos.ver','pedidos.gestionar')));
CREATE POLICY crear ON pedido_detalle FOR INSERT WITH CHECK ((SELECT tiene_permiso('pedidos.gestionar'))
    AND EXISTS (SELECT 1 FROM pedido p WHERE p.id = id_pedido AND p.estado = 'solicitado'));

-- Los gastos creados por una planilla aprobada no se tocan a mano.
ALTER TABLE gasto ENABLE ROW LEVEL SECURITY;
CREATE POLICY leer      ON gasto FOR SELECT USING ((SELECT tiene_permiso('costos.ver','costos.gestionar','contabilidad.ver')));
CREATE POLICY crear     ON gasto FOR INSERT WITH CHECK ((SELECT tiene_permiso('costos.gestionar')) AND id_planilla IS NULL);
CREATE POLICY modificar ON gasto FOR UPDATE USING ((SELECT tiene_permiso('costos.gestionar')) AND id_planilla IS NULL);
CREATE POLICY eliminar  ON gasto FOR DELETE USING ((SELECT tiene_permiso('costos.gestionar')) AND id_planilla IS NULL);

-- Una planilla aprobada queda congelada.
ALTER TABLE planilla ENABLE ROW LEVEL SECURITY;
CREATE POLICY leer     ON planilla FOR SELECT USING ((SELECT tiene_permiso('planilla.ver','planilla.gestionar','planilla.aprobar')));
CREATE POLICY crear    ON planilla FOR INSERT WITH CHECK ((SELECT tiene_permiso('planilla.gestionar')) AND estado = 'borrador');
CREATE POLICY eliminar ON planilla FOR DELETE USING ((SELECT tiene_permiso('planilla.gestionar')) AND estado = 'borrador');
ALTER TABLE planilla_detalle ENABLE ROW LEVEL SECURITY;
CREATE POLICY leer      ON planilla_detalle FOR SELECT USING ((SELECT tiene_permiso('planilla.ver','planilla.gestionar','planilla.aprobar')));
CREATE POLICY crear     ON planilla_detalle FOR INSERT WITH CHECK ((SELECT tiene_permiso('planilla.gestionar'))
    AND EXISTS (SELECT 1 FROM planilla p WHERE p.id = id_planilla AND p.estado = 'borrador'));
CREATE POLICY modificar ON planilla_detalle FOR UPDATE USING ((SELECT tiene_permiso('planilla.gestionar'))
    AND EXISTS (SELECT 1 FROM planilla p WHERE p.id = id_planilla AND p.estado = 'borrador'));
CREATE POLICY eliminar  ON planilla_detalle FOR DELETE USING ((SELECT tiene_permiso('planilla.gestionar'))
    AND EXISTS (SELECT 1 FROM planilla p WHERE p.id = id_planilla AND p.estado = 'borrador'));

-- Marca y parámetros: el nombre y el logo se muestran antes de iniciar sesión.
ALTER TABLE negocio ENABLE ROW LEVEL SECURITY;
CREATE POLICY leer      ON negocio FOR SELECT USING (TRUE);
CREATE POLICY modificar ON negocio FOR UPDATE USING ((SELECT tiene_permiso('configuracion.editar')));
ALTER TABLE tramo_ir ENABLE ROW LEVEL SECURITY;
CREATE POLICY leer      ON tramo_ir FOR SELECT USING (TRUE);
CREATE POLICY crear     ON tramo_ir FOR INSERT WITH CHECK ((SELECT tiene_permiso('configuracion.editar')));
CREATE POLICY modificar ON tramo_ir FOR UPDATE USING ((SELECT tiene_permiso('configuracion.editar')));
CREATE POLICY eliminar  ON tramo_ir FOR DELETE USING ((SELECT tiene_permiso('configuracion.editar')));

ALTER TABLE usuario ENABLE ROW LEVEL SECURITY;
CREATE POLICY leer ON usuario FOR SELECT USING ((SELECT usuario_actual()) IS NOT NULL);
ALTER TABLE rol ENABLE ROW LEVEL SECURITY;
CREATE POLICY leer ON rol FOR SELECT USING ((SELECT usuario_actual()) IS NOT NULL);
ALTER TABLE rol_permiso ENABLE ROW LEVEL SECURITY;
CREATE POLICY leer ON rol_permiso FOR SELECT USING ((SELECT usuario_actual()) IS NOT NULL);
ALTER TABLE sesion ENABLE ROW LEVEL SECURITY;      -- sin políticas: la aplicación nunca la lee
ALTER TABLE respaldo ENABLE ROW LEVEL SECURITY;
CREATE POLICY leer ON respaldo FOR SELECT USING ((SELECT usuario_actual()) IS NOT NULL);
