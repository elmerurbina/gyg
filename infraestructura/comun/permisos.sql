-- Privilegios del rol con el que se conecta la aplicación. Se vuelve a aplicar en cada actualización.
-- Variables psql: app, dueno
REVOKE ALL ON ALL TABLES    IN SCHEMA public FROM PUBLIC, :"app";
REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM PUBLIC, :"app";
REVOKE ALL ON ALL FUNCTIONS IN SCHEMA public FROM PUBLIC, :"app";
REVOKE ALL ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO :"app";
-- Las funciones del dueño necesitan pgcrypto; la aplicación no.
GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA public TO :"dueno";

GRANT SELECT ON negocio, tramo_ir, permiso, rol, rol_permiso, auditoria, categoria, producto, cliente, proforma, proforma_detalle,
    factura, factura_detalle, proveedor, pedido, pedido_detalle, empleado, planilla, planilla_detalle, categoria_gasto, gasto,
    respaldo, migracion TO :"app";
-- Nunca se expone clave_hash.
GRANT SELECT (id, username, nombre_completo, id_rol, activo, debe_cambiar_clave, bloqueado_hasta, ultimo_acceso, creado_en)
    ON usuario TO :"app";

GRANT INSERT, UPDATE, DELETE ON tramo_ir, categoria, producto, cliente, proveedor, empleado, categoria_gasto, gasto, planilla_detalle TO :"app";
GRANT INSERT ON pedido, pedido_detalle TO :"app";
GRANT INSERT, DELETE ON planilla TO :"app";
GRANT UPDATE ON negocio TO :"app";
GRANT USAGE ON SEQUENCE categoria_id_seq, producto_id_seq, cliente_id_seq, proveedor_id_seq, empleado_id_seq, categoria_gasto_id_seq,
    gasto_id_seq, planilla_id_seq, planilla_detalle_id_seq, pedido_id_seq, pedido_detalle_id_seq TO :"app";

GRANT EXECUTE ON FUNCTION usuario_actual(), tiene_permiso(TEXT[]), fn_requiere_configuracion(),
    fn_configuracion_inicial(TEXT,TEXT,TEXT,TEXT), fn_login(TEXT,TEXT,TEXT), fn_cerrar_sesion(), fn_cambiar_mi_clave(TEXT,TEXT),
    fn_guardar_usuario(INT,TEXT,TEXT,INT,BOOLEAN,TEXT), fn_guardar_rol(INT,TEXT,TEXT,TEXT[]), fn_eliminar_rol(INT),
    fn_registrar_venta(TEXT,TEXT,TEXT,TEXT,JSONB), fn_registrar_proforma(TEXT,TEXT,TEXT,JSONB), fn_completar_proforma(INT,TEXT),
    fn_pagar_credito(INT), fn_recibir_pedido(INT), fn_aprobar_planilla(INT), fn_generar_recurrentes(DATE) TO :"app";
