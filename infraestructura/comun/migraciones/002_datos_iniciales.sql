-- Negocio+ | 002: catálogo de permisos, roles base y parámetros.
INSERT INTO negocio (id) VALUES (1);

INSERT INTO tramo_ir (desde, impuesto_base, porcentaje) VALUES
    (0, 0, 0), (100000, 0, 15), (200000, 15000, 20), (350000, 45000, 25), (500000, 82500, 30);

INSERT INTO permiso (orden, codigo, modulo, descripcion) VALUES
    (10,  'inventario.ver',       'Inventario',   'Ver productos y existencias'),
    (11,  'inventario.editar',    'Inventario',   'Crear, modificar y eliminar productos y categorías'),
    (20,  'ventas.ver',           'Ventas',       'Ver historial de facturas'),
    (21,  'ventas.crear',         'Ventas',       'Registrar ventas'),
    (22,  'ventas.creditos',      'Ventas',       'Marcar créditos como pagados'),
    (30,  'proformas.gestionar',  'Proformas',    'Crear y consultar proformas'),
    (40,  'pedidos.ver',          'Pedidos',      'Ver pedidos y proveedores'),
    (41,  'pedidos.gestionar',    'Pedidos',      'Crear y recibir pedidos, administrar proveedores'),
    (50,  'clientes.ver',         'Clientes',     'Ver clientes y sus créditos'),
    (51,  'clientes.editar',      'Clientes',     'Crear y modificar clientes'),
    (60,  'costos.ver',           'Costos',       'Ver costos y gastos'),
    (61,  'costos.gestionar',     'Costos',       'Registrar, modificar y eliminar costos'),
    (70,  'empleados.ver',        'Empleados',    'Ver empleados y salarios'),
    (71,  'empleados.gestionar',  'Empleados',    'Crear, modificar y dar de baja empleados'),
    (80,  'planilla.ver',         'Planilla',     'Ver planillas'),
    (81,  'planilla.gestionar',   'Planilla',     'Generar y editar planillas en borrador'),
    (82,  'planilla.aprobar',     'Planilla',     'Aprobar planillas y registrar su costo'),
    (90,  'contabilidad.ver',     'Contabilidad', 'Ver reportes contables'),
    (91,  'graficos.ver',         'Gráficos',     'Ver reportes gráficos'),
    (100, 'usuarios.gestionar',   'Usuarios',     'Administrar usuarios, roles y permisos'),
    (110, 'auditoria.ver',        'Auditoría',    'Consultar la bitácora de auditoría'),
    (120, 'configuracion.editar', 'Mi negocio',   'Cambiar nombre, logo y datos del negocio');

INSERT INTO rol (nombre, descripcion, es_sistema) VALUES
    ('Administrador', 'Acceso total al sistema', TRUE),
    ('Gerente',       'Opera todo el negocio, sin administrar usuarios ni auditoría', FALSE),
    ('Cajero',        'Ventas, proformas y clientes', FALSE),
    ('Bodeguero',     'Inventario y pedidos', FALSE),
    ('Contador',      'Costos, planilla y reportes', FALSE);

INSERT INTO rol_permiso (id_rol, permiso)
SELECT r.id, p.codigo FROM rol r JOIN permiso p ON
    r.nombre = 'Administrador'
 OR (r.nombre = 'Gerente'   AND p.codigo NOT IN ('usuarios.gestionar','auditoria.ver'))
 OR (r.nombre = 'Cajero'    AND p.codigo IN ('inventario.ver','ventas.ver','ventas.crear','proformas.gestionar','clientes.ver','clientes.editar'))
 OR (r.nombre = 'Bodeguero' AND p.codigo IN ('inventario.ver','inventario.editar','pedidos.ver','pedidos.gestionar'))
 OR (r.nombre = 'Contador'  AND p.codigo IN ('ventas.ver','clientes.ver','costos.ver','costos.gestionar','empleados.ver',
                                             'planilla.ver','planilla.gestionar','contabilidad.ver','graficos.ver'));

INSERT INTO categoria_gasto (nombre) VALUES
    ('Alquiler'), ('Energía eléctrica'), ('Agua'), ('Internet y telefonía'), ('Transporte'), ('Impuestos'),
    ('Mantenimiento'), ('Publicidad'), ('Papelería y suministros'), ('Planilla'), ('Otros');
