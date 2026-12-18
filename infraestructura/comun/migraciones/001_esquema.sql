-- Negocio+ | 001: tablas del negocio.
-- Cada negocio vive en su propia base de datos, por eso no hay columna "id_negocio".

CREATE TABLE negocio (
    id              INT PRIMARY KEY DEFAULT 1 CHECK (id = 1),   -- una sola fila
    nombre          TEXT NOT NULL DEFAULT 'Mi negocio',
    eslogan         TEXT,
    propietario     TEXT,
    ruc             TEXT,
    telefono        TEXT,
    email           TEXT,
    direccion       TEXT,
    logo            BYTEA CHECK (logo IS NULL OR octet_length(logo) <= 2097152),
    titulo_factura  TEXT NOT NULL DEFAULT 'FACTURA',
    serie_factura   TEXT NOT NULL DEFAULT 'A',
    pie_factura     TEXT NOT NULL DEFAULT '¡Gracias por su compra!',
    umbral_stock    INT NOT NULL DEFAULT 10 CHECK (umbral_stock >= 0),
    -- Parámetros de planilla (Nicaragua); editables porque la ley cambia.
    planilla_frecuencia   TEXT NOT NULL DEFAULT 'quincenal' CHECK (planilla_frecuencia IN ('quincenal','mensual')),
    planilla_automatica   BOOLEAN NOT NULL DEFAULT FALSE,
    inss_laboral          NUMERIC(6,3) NOT NULL DEFAULT 7    CHECK (inss_laboral BETWEEN 0 AND 100),
    inss_patronal_menor   NUMERIC(6,3) NOT NULL DEFAULT 21.5 CHECK (inss_patronal_menor BETWEEN 0 AND 100),
    inss_patronal_mayor   NUMERIC(6,3) NOT NULL DEFAULT 22.5 CHECK (inss_patronal_mayor BETWEEN 0 AND 100),
    inatec                NUMERIC(6,3) NOT NULL DEFAULT 2    CHECK (inatec BETWEEN 0 AND 100),
    actualizado_en  TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Tarifa progresiva anual del IR sobre rentas del trabajo (Ley 822, art. 23).
CREATE TABLE tramo_ir (
    desde       NUMERIC(14,2) PRIMARY KEY CHECK (desde >= 0),
    impuesto_base NUMERIC(14,2) NOT NULL CHECK (impuesto_base >= 0),
    porcentaje  NUMERIC(6,3) NOT NULL CHECK (porcentaje BETWEEN 0 AND 100)
);

-- ---------- Seguridad ----------
CREATE TABLE permiso (
    codigo      TEXT PRIMARY KEY,
    modulo      TEXT NOT NULL,
    descripcion TEXT NOT NULL,
    orden       INT NOT NULL
);

CREATE TABLE rol (
    id          SERIAL PRIMARY KEY,
    nombre      TEXT NOT NULL CHECK (btrim(nombre) <> ''),
    descripcion TEXT,
    es_sistema  BOOLEAN NOT NULL DEFAULT FALSE
);
CREATE UNIQUE INDEX rol_nombre_uq ON rol (lower(nombre));

CREATE TABLE rol_permiso (
    id_rol  INT  NOT NULL REFERENCES rol(id) ON DELETE CASCADE,
    permiso TEXT NOT NULL REFERENCES permiso(codigo),
    PRIMARY KEY (id_rol, permiso)
);

CREATE TABLE usuario (
    id               SERIAL PRIMARY KEY,
    username         TEXT NOT NULL CHECK (btrim(username) <> ''),
    nombre_completo  TEXT NOT NULL,
    clave_hash       TEXT NOT NULL,
    id_rol           INT NOT NULL REFERENCES rol(id),
    activo           BOOLEAN NOT NULL DEFAULT TRUE,
    debe_cambiar_clave BOOLEAN NOT NULL DEFAULT FALSE,
    intentos_fallidos INT NOT NULL DEFAULT 0,
    bloqueado_hasta  TIMESTAMP,
    ultimo_acceso    TIMESTAMP,
    creado_en        TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX usuario_username_uq ON usuario (lower(username));

CREATE TABLE sesion (
    token_hash  BYTEA PRIMARY KEY,
    id_usuario  INT NOT NULL REFERENCES usuario(id) ON DELETE CASCADE,
    equipo      TEXT,
    creada_en   TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    expira_en   TIMESTAMP NOT NULL
);

CREATE TABLE auditoria (
    id               BIGSERIAL PRIMARY KEY,
    fecha            TIMESTAMP NOT NULL DEFAULT clock_timestamp(),
    id_usuario       INT,
    usuario          TEXT NOT NULL,
    accion           TEXT NOT NULL,
    tabla            TEXT,
    registro_id      TEXT,
    datos_anteriores JSONB,
    datos_nuevos     JSONB
);
CREATE INDEX auditoria_fecha_ix ON auditoria (fecha DESC);

-- ---------- Inventario ----------
CREATE TABLE categoria (
    id     SERIAL PRIMARY KEY,
    nombre TEXT NOT NULL CHECK (btrim(nombre) <> '')
);
CREATE UNIQUE INDEX categoria_nombre_uq ON categoria (lower(nombre));

CREATE TABLE producto (
    id                SERIAL PRIMARY KEY,
    nombre            TEXT NOT NULL CHECK (btrim(nombre) <> ''),
    descripcion       TEXT,
    categoria         TEXT,
    precio_inventario NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (precio_inventario >= 0),
    precio_venta      NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (precio_venta >= 0),
    stock             INT NOT NULL DEFAULT 0,
    codigo            TEXT,
    fecha_vencimiento DATE,
    iva               NUMERIC(5,2) NOT NULL DEFAULT 0 CHECK (iva BETWEEN 0 AND 100),
    descuento         NUMERIC(5,2) NOT NULL DEFAULT 0 CHECK (descuento BETWEEN 0 AND 100),
    precio_final      NUMERIC(14,2) GENERATED ALWAYS AS
                      (round(precio_venta * (1 - descuento / 100) * (1 + iva / 100), 2)) STORED,
    activo            BOOLEAN NOT NULL DEFAULT TRUE
);
CREATE UNIQUE INDEX producto_codigo_uq ON producto (codigo) WHERE activo AND codigo IS NOT NULL;

-- ---------- Clientes y ventas ----------
CREATE TABLE cliente (
    id        SERIAL PRIMARY KEY,
    nombre    TEXT NOT NULL CHECK (btrim(nombre) <> ''),
    telefono  TEXT,
    ubicacion TEXT
);

CREATE TABLE proforma (
    id         SERIAL PRIMARY KEY,
    id_cliente INT NOT NULL REFERENCES cliente(id),
    id_usuario INT REFERENCES usuario(id),
    fecha      TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    subtotal   NUMERIC(14,2) NOT NULL DEFAULT 0,
    descuento  NUMERIC(14,2) NOT NULL DEFAULT 0,
    iva        NUMERIC(14,2) NOT NULL DEFAULT 0,
    total      NUMERIC(14,2) NOT NULL DEFAULT 0,
    estado     TEXT NOT NULL DEFAULT 'Pendiente' CHECK (estado IN ('Pendiente','Finalizada'))
);

CREATE TABLE proforma_detalle (
    id              SERIAL PRIMARY KEY,
    id_proforma     INT NOT NULL REFERENCES proforma(id) ON DELETE CASCADE,
    id_producto     INT NOT NULL REFERENCES producto(id),
    cantidad        INT NOT NULL CHECK (cantidad > 0),
    precio_unitario NUMERIC(14,2) NOT NULL,
    iva             NUMERIC(5,2) NOT NULL DEFAULT 0,
    descuento       NUMERIC(5,2) NOT NULL DEFAULT 0,
    subtotal        NUMERIC(14,2) NOT NULL      -- total de la línea (con descuento e IVA)
);
CREATE INDEX proforma_detalle_proforma_ix ON proforma_detalle (id_proforma);

CREATE TABLE factura (
    id          SERIAL PRIMARY KEY,
    id_cliente  INT NOT NULL REFERENCES cliente(id),
    id_proforma INT UNIQUE REFERENCES proforma(id),
    id_usuario  INT REFERENCES usuario(id),
    fecha       TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    estado_pago TEXT NOT NULL CHECK (estado_pago IN ('contado','credito')),
    pagado      BOOLEAN NOT NULL,
    fecha_pago  TIMESTAMP,
    subtotal    NUMERIC(14,2) NOT NULL DEFAULT 0,   -- antes de descuento e IVA
    descuento   NUMERIC(14,2) NOT NULL DEFAULT 0,
    iva         NUMERIC(14,2) NOT NULL DEFAULT 0,
    total       NUMERIC(14,2) NOT NULL DEFAULT 0
);
CREATE INDEX factura_fecha_ix ON factura (fecha);
CREATE INDEX factura_cliente_ix ON factura (id_cliente);

CREATE TABLE factura_detalle (
    id              SERIAL PRIMARY KEY,
    id_factura      INT NOT NULL REFERENCES factura(id),
    id_producto     INT NOT NULL REFERENCES producto(id),
    cantidad        INT NOT NULL CHECK (cantidad > 0),
    precio_unitario NUMERIC(14,2) NOT NULL,
    costo_unitario  NUMERIC(14,2) NOT NULL DEFAULT 0,  -- costo al momento de vender
    iva             NUMERIC(5,2) NOT NULL DEFAULT 0,
    descuento       NUMERIC(5,2) NOT NULL DEFAULT 0,
    subtotal        NUMERIC(14,2) NOT NULL
);
CREATE INDEX factura_detalle_factura_ix ON factura_detalle (id_factura);
CREATE INDEX factura_detalle_producto_ix ON factura_detalle (id_producto);

-- ---------- Proveedores y pedidos ----------
CREATE TABLE proveedor (
    id        SERIAL PRIMARY KEY,
    nombre    TEXT NOT NULL CHECK (btrim(nombre) <> ''),
    telefono  TEXT,
    direccion TEXT,
    ubicacion TEXT
);

CREATE TABLE pedido (
    id              SERIAL PRIMARY KEY,
    id_proveedor    INT NOT NULL REFERENCES proveedor(id),
    fecha_solicitud TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    fecha_recibido  TIMESTAMP,
    estado          TEXT NOT NULL DEFAULT 'solicitado' CHECK (estado IN ('solicitado','recibido'))
);

CREATE TABLE pedido_detalle (
    id            SERIAL PRIMARY KEY,
    id_pedido     INT NOT NULL REFERENCES pedido(id),
    id_producto   INT NOT NULL REFERENCES producto(id),
    cantidad      INT NOT NULL CHECK (cantidad > 0),
    precio_compra NUMERIC(14,2) NOT NULL DEFAULT 0,
    precio_venta  NUMERIC(14,2) NOT NULL DEFAULT 0
);
CREATE INDEX pedido_detalle_pedido_ix ON pedido_detalle (id_pedido);

-- ---------- Empleados y planilla ----------
CREATE TABLE empleado (
    id             SERIAL PRIMARY KEY,
    nombre         TEXT NOT NULL CHECK (btrim(nombre) <> ''),
    cedula         TEXT,
    numero_inss    TEXT,
    cargo          TEXT,
    telefono       TEXT,
    direccion      TEXT,
    email          TEXT,
    cuenta_bancaria TEXT,
    salario_mensual NUMERIC(14,2) NOT NULL CHECK (salario_mensual > 0),
    fecha_ingreso  DATE NOT NULL DEFAULT CURRENT_DATE,
    fecha_salida   DATE,
    activo         BOOLEAN NOT NULL DEFAULT TRUE,
    CHECK (fecha_salida IS NULL OR fecha_salida >= fecha_ingreso)
);
CREATE UNIQUE INDEX empleado_cedula_uq ON empleado (upper(cedula)) WHERE cedula IS NOT NULL;

CREATE TABLE planilla (
    id              SERIAL PRIMARY KEY,
    frecuencia      TEXT NOT NULL CHECK (frecuencia IN ('quincenal','mensual')),
    periodo_inicio  DATE NOT NULL,
    periodo_fin     DATE NOT NULL,
    estado          TEXT NOT NULL DEFAULT 'borrador' CHECK (estado IN ('borrador','aprobada')),
    generada_en     TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    aprobada_en     TIMESTAMP,
    aprobada_por    INT REFERENCES usuario(id),
    UNIQUE (periodo_inicio, periodo_fin),
    CHECK (periodo_fin >= periodo_inicio)
);

CREATE TABLE planilla_detalle (
    id               SERIAL PRIMARY KEY,
    id_planilla      INT NOT NULL REFERENCES planilla(id) ON DELETE CASCADE,
    id_empleado      INT NOT NULL REFERENCES empleado(id),
    empleado         TEXT NOT NULL,
    cargo            TEXT,
    salario_mensual  NUMERIC(14,2) NOT NULL,
    dias             NUMERIC(5,2)  NOT NULL CHECK (dias >= 0),
    horas_extra      NUMERIC(6,2)  NOT NULL DEFAULT 0 CHECK (horas_extra >= 0),
    otros_ingresos   NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (otros_ingresos >= 0),
    otras_deducciones NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (otras_deducciones >= 0),
    salario_ordinario NUMERIC(14,2) NOT NULL,
    pago_horas_extra NUMERIC(14,2) NOT NULL DEFAULT 0,
    total_devengado  NUMERIC(14,2) NOT NULL,
    inss_laboral     NUMERIC(14,2) NOT NULL,
    ir               NUMERIC(14,2) NOT NULL,
    neto             NUMERIC(14,2) NOT NULL CHECK (neto >= 0),
    inss_patronal    NUMERIC(14,2) NOT NULL,
    inatec           NUMERIC(14,2) NOT NULL,
    vacaciones       NUMERIC(14,2) NOT NULL DEFAULT 0,
    aguinaldo        NUMERIC(14,2) NOT NULL DEFAULT 0,
    UNIQUE (id_planilla, id_empleado)
);

-- ---------- Costos ----------
CREATE TABLE categoria_gasto (
    id     SERIAL PRIMARY KEY,
    nombre TEXT NOT NULL CHECK (btrim(nombre) <> '')
);
CREATE UNIQUE INDEX categoria_gasto_nombre_uq ON categoria_gasto (lower(nombre));

CREATE TABLE gasto (
    id           SERIAL PRIMARY KEY,
    fecha        DATE NOT NULL DEFAULT CURRENT_DATE,
    id_categoria INT NOT NULL REFERENCES categoria_gasto(id),
    descripcion  TEXT NOT NULL CHECK (btrim(descripcion) <> ''),
    monto        NUMERIC(14,2) NOT NULL CHECK (monto > 0),
    id_proveedor INT REFERENCES proveedor(id) ON DELETE SET NULL,
    metodo_pago  TEXT NOT NULL DEFAULT 'Efectivo',
    comprobante  TEXT,
    pagado       BOOLEAN NOT NULL DEFAULT TRUE,
    recurrente   BOOLEAN NOT NULL DEFAULT FALSE,
    id_origen    INT REFERENCES gasto(id) ON DELETE SET NULL,  -- gasto recurrente del que proviene
    id_planilla  INT REFERENCES planilla(id),
    id_usuario   INT REFERENCES usuario(id)
);
CREATE INDEX gasto_fecha_ix ON gasto (fecha);

-- Lo escribe el contenedor de respaldos; la aplicación solo lo lee.
CREATE TABLE respaldo (
    id      BIGSERIAL PRIMARY KEY,
    fecha   TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    archivo TEXT NOT NULL,
    bytes   BIGINT NOT NULL
);
