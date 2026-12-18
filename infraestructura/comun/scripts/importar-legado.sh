#!/bin/sh
# Importa los datos del sistema anterior (base "sacuanjoche") a una base de Negocio+ recién creada.
# Uso: importar-legado.sh <base> <respaldo.sql|respaldo.dump>
# El respaldo se obtiene con pg_dump; la base anterior nunca se modifica.
set -eu
BASE="$1"; ARCHIVO="$2"; DUENO="${BASE}_dueno"; TMP="importacion_$$"
case "$BASE" in ''|*[!a-z0-9_]*) echo "Nombre de base inválido" >&2; exit 1;; esac
q() { psql -X -q -v ON_ERROR_STOP=1 "$@"; }
if [ "$(q -At -d "$BASE" -c 'SELECT (SELECT count(*) FROM producto) + (SELECT count(*) FROM factura) + (SELECT count(*) FROM cliente) + (SELECT count(*) FROM proveedor) + (SELECT count(*) FROM categoria)')" != "0" ]; then
    echo "La base $BASE ya tiene datos; la importación solo se permite en una instalación nueva." >&2; exit 1
fi
limpiar() { psql -X -q -d postgres -c "DROP DATABASE IF EXISTS $TMP" 2>/dev/null || true; }
trap limpiar EXIT
q -d postgres -c "CREATE DATABASE $TMP TEMPLATE template0 ENCODING 'UTF8'" -c "REVOKE ALL ON DATABASE $TMP FROM PUBLIC"
# El respaldo solo se carga en una base temporal que se elimina al final.
if pg_restore --list "$ARCHIVO" > /dev/null 2>&1; then
    pg_restore -d "$TMP" --no-owner --no-privileges "$ARCHIVO" || echo "Aviso: hubo objetos que no se pudieron leer; se continúa con las tablas." >&2
else
    psql -X -q -d "$TMP" -f "$ARCHIVO" > /dev/null 2> /tmp/legado.err || true
fi
faltan=$(q -At -d "$TMP" -c "SELECT string_agg(t, ', ') FROM unnest(ARRAY['producto','cliente','proveedor','factura','factura_detalle','proforma','proforma_detalle','pedido','pedido_detalle']) t WHERE to_regclass('public.' || t) IS NULL")
if [ -n "$faltan" ]; then
    echo "El archivo no es un respaldo completo del sistema anterior. Faltan las tablas: $faltan. Genérelo con: pg_dump -U postgres -f anterior.sql <base>" >&2; exit 1
fi
q -d "$TMP" <<'SQL'
ALTER SCHEMA public RENAME TO legado;
-- Columnas que existían solo en algunas instalaciones.
ALTER TABLE legado.factura  ADD COLUMN IF NOT EXISTS pagado BOOLEAN, ADD COLUMN IF NOT EXISTS id_proforma INT;
ALTER TABLE legado.proforma ADD COLUMN IF NOT EXISTS estado VARCHAR;
CREATE TABLE IF NOT EXISTS legado.categoria (id SERIAL, nombre VARCHAR);
SQL
{
    echo 'DROP SCHEMA IF EXISTS legado CASCADE;'
    pg_dump -d "$TMP" --no-owner --no-privileges --section=pre-data --section=data -n legado \
        -t legado.producto -t legado.categoria -t legado.cliente -t legado.proveedor -t legado.factura -t legado.factura_detalle \
        -t legado.proforma -t legado.proforma_detalle -t legado.pedido -t legado.pedido_detalle |
        sed 's/^CREATE TABLE legado\.producto /CREATE SCHEMA IF NOT EXISTS legado;\n&/' | grep -v '^\\\(un\)\?restrict'
} > /tmp/legado.sql
# Garantiza que el esquema exista antes de cualquier objeto, sin importar el orden del volcado.
{ echo 'DROP SCHEMA IF EXISTS legado CASCADE; CREATE SCHEMA legado;'; sed '/^DROP SCHEMA IF EXISTS legado/d; /^CREATE SCHEMA/d' /tmp/legado.sql; cat <<'SQL'
SET search_path = public;
INSERT INTO categoria (nombre) SELECT DISTINCT ON (lower(btrim(n))) btrim(n)
  FROM (SELECT nombre AS n FROM legado.categoria UNION ALL SELECT categoria FROM legado.producto) x WHERE btrim(n) <> '';
INSERT INTO producto (id, nombre, descripcion, categoria, precio_inventario, precio_venta, stock, codigo, fecha_vencimiento, iva, descuento)
SELECT id, coalesce(nullif(btrim(nombre), ''), 'Producto ' || id), descripcion, nullif(btrim(categoria), ''), greatest(coalesce(precio_inventario, 0), 0),
       greatest(coalesce(precio_venta, 0), 0), coalesce(stock, 0), nullif(btrim(codigo), ''), fecha_vencimiento,
       least(greatest(coalesce(iva, 0), 0), 100), least(greatest(coalesce(descuento, 0), 0), 100) FROM legado.producto;
INSERT INTO cliente (id, nombre, telefono, ubicacion)
SELECT id, coalesce(nullif(btrim(nombre), ''), 'Cliente ' || id), nullif(btrim(telefono), ''), nullif(btrim(ubicacion), '') FROM legado.cliente;
SELECT setval('cliente_id_seq', coalesce((SELECT max(id) FROM cliente), 0) + 1, false);
INSERT INTO cliente (nombre) SELECT 'Consumidor final'
 WHERE EXISTS (SELECT 1 FROM legado.factura WHERE id_cliente IS NULL UNION ALL SELECT 1 FROM legado.proforma WHERE id_cliente IS NULL);
INSERT INTO proveedor (id, nombre, telefono, direccion, ubicacion)
SELECT id, coalesce(nullif(btrim(nombre), ''), 'Proveedor ' || id), telefono, direccion, ubicacion FROM legado.proveedor;

INSERT INTO proforma (id, id_cliente, fecha, total, estado)
SELECT id, coalesce(id_cliente, (SELECT id FROM cliente WHERE nombre = 'Consumidor final' ORDER BY id DESC LIMIT 1)), coalesce(fecha, LOCALTIMESTAMP), coalesce(total, 0),
       CASE WHEN estado = 'Finalizada' THEN 'Finalizada' ELSE 'Pendiente' END FROM legado.proforma;
INSERT INTO proforma_detalle (id, id_proforma, id_producto, cantidad, precio_unitario, iva, descuento, subtotal)
SELECT d.id, d.id_proforma, d.id_producto, d.cantidad, coalesce(d.precio_unitario, 0), p.iva, p.descuento, coalesce(d.subtotal, 0)
  FROM legado.proforma_detalle d JOIN producto p ON p.id = d.id_producto JOIN proforma f ON f.id = d.id_proforma WHERE d.cantidad > 0;

INSERT INTO factura (id, id_cliente, id_proforma, fecha, estado_pago, pagado, fecha_pago, total)
SELECT f.id, coalesce(f.id_cliente, (SELECT id FROM cliente WHERE nombre = 'Consumidor final' ORDER BY id DESC LIMIT 1)),
       CASE WHEN row_number() OVER (PARTITION BY f.id_proforma ORDER BY f.id) = 1 AND EXISTS (SELECT 1 FROM proforma p WHERE p.id = f.id_proforma) THEN f.id_proforma END,
       coalesce(f.fecha, LOCALTIMESTAMP), CASE WHEN f.estado_pago = 'credito' THEN 'credito' ELSE 'contado' END,
       f.estado_pago IS DISTINCT FROM 'credito' OR coalesce(f.pagado, FALSE),
       CASE WHEN f.estado_pago IS DISTINCT FROM 'credito' OR f.pagado THEN f.fecha END, coalesce(f.total, 0) FROM legado.factura f;
INSERT INTO factura_detalle (id, id_factura, id_producto, cantidad, precio_unitario, costo_unitario, iva, descuento, subtotal)
SELECT d.id, d.id_factura, d.id_producto, d.cantidad, coalesce(d.precio_unitario, 0), p.precio_inventario, p.iva, p.descuento, coalesce(d.subtotal, 0)
  FROM legado.factura_detalle d JOIN producto p ON p.id = d.id_producto JOIN factura f ON f.id = d.id_factura WHERE d.cantidad > 0;
-- El sistema anterior solo guardaba el total: se conserva tal cual y la diferencia con el detalle se reparte en IVA o descuento.
UPDATE factura f SET subtotal = x.s, iva = greatest(f.total - x.s, 0), descuento = greatest(x.s - f.total, 0)
  FROM (SELECT id_factura, sum(cantidad * precio_unitario) AS s FROM factura_detalle GROUP BY 1) x WHERE x.id_factura = f.id;
UPDATE proforma f SET subtotal = x.s, iva = greatest(f.total - x.s, 0), descuento = greatest(x.s - f.total, 0)
  FROM (SELECT id_proforma, sum(cantidad * precio_unitario) AS s FROM proforma_detalle GROUP BY 1) x WHERE x.id_proforma = f.id;

INSERT INTO pedido (id, id_proveedor, fecha_solicitud, fecha_recibido, estado)
SELECT d.id, d.id_proveedor, coalesce(d.fecha_solicitud, LOCALTIMESTAMP), d.fecha_recibido, CASE WHEN d.estado = 'recibido' THEN 'recibido' ELSE 'solicitado' END
  FROM legado.pedido d JOIN proveedor p ON p.id = d.id_proveedor;
INSERT INTO pedido_detalle (id, id_pedido, id_producto, cantidad, precio_compra, precio_venta)
SELECT d.id, d.id_pedido, d.id_producto, d.cantidad, coalesce(d.precio_compra, 0), coalesce(d.precio_venta, 0)
  FROM legado.pedido_detalle d JOIN pedido p ON p.id = d.id_pedido JOIN producto r ON r.id = d.id_producto WHERE d.cantidad > 0;

SELECT setval(pg_get_serial_sequence(t, 'id'), coalesce(m, 0) + 1, false) FROM (VALUES
  ('producto', (SELECT max(id) FROM producto)), ('cliente', (SELECT max(id) FROM cliente)), ('proveedor', (SELECT max(id) FROM proveedor)),
  ('proforma', (SELECT max(id) FROM proforma)), ('proforma_detalle', (SELECT max(id) FROM proforma_detalle)),
  ('factura', (SELECT max(id) FROM factura)), ('factura_detalle', (SELECT max(id) FROM factura_detalle)),
  ('pedido', (SELECT max(id) FROM pedido)), ('pedido_detalle', (SELECT max(id) FROM pedido_detalle))) v(t, m);
DROP SCHEMA legado CASCADE;
\pset tuples_only on
SELECT format('Importado: %s productos, %s clientes, %s facturas (total C$ %s), %s proformas, %s pedidos',
  (SELECT count(*) FROM producto), (SELECT count(*) FROM cliente), (SELECT count(*) FROM factura),
  (SELECT coalesce(sum(total), 0) FROM factura), (SELECT count(*) FROM proforma), (SELECT count(*) FROM pedido));
SQL
} | q -1 -d "$BASE" -f - | grep -E 'Importado' || { echo "La importación falló; no se guardó nada." >&2; exit 1; }
rm -f /tmp/legado.sql
