# 2. Base de datos

[← Índice](README.md)

Cada negocio tiene su propia base, por eso ninguna tabla lleva una columna "negocio". El esquema se define en `infraestructura/comun/migraciones`.

## Modelo

### Ventas e inventario

```mermaid
erDiagram
    cliente ||--o{ factura : compra
    cliente ||--o{ proforma : cotiza
    proforma |o--o| factura : "se convierte en"
    factura ||--|{ factura_detalle : contiene
    proforma ||--|{ proforma_detalle : contiene
    producto ||--o{ factura_detalle : "se vende en"
    producto ||--o{ proforma_detalle : "se cotiza en"
    proveedor ||--o{ pedido : recibe
    pedido ||--|{ pedido_detalle : contiene
    producto ||--o{ pedido_detalle : "se pide en"
    usuario ||--o{ factura : registra
```

### Costos, planilla y seguridad

```mermaid
erDiagram
    categoria_gasto ||--o{ gasto : clasifica
    proveedor |o--o{ gasto : "opcional"
    planilla |o--o| gasto : "al aprobarse crea"
    gasto |o--o{ gasto : "mensual genera"
    planilla ||--|{ planilla_detalle : contiene
    empleado ||--o{ planilla_detalle : cobra
    rol ||--o{ usuario : tiene
    rol ||--o{ rol_permiso : otorga
    permiso ||--o{ rol_permiso : "se otorga en"
    usuario ||--o{ sesion : abre
```

## Tablas

| Tabla | Contenido | Detalles importantes |
|---|---|---|
| `negocio` | Nombre, logo, textos y parámetros de planilla | Siempre una sola fila |
| `tramo_ir` | Tabla progresiva anual del IR | Debe existir un tramo que empiece en 0 |
| `producto` | Inventario | `precio_final` se calcula solo. Eliminar marca `activo = false`. El código de barras no se repite entre productos activos |
| `categoria` | Categorías de producto | El producto guarda el nombre como texto |
| `cliente` | Clientes | Se crea solo al vender si no existe la combinación de nombre y teléfono |
| `factura`, `factura_detalle` | Ventas | El detalle guarda el precio **y el costo** del momento de la venta |
| `proforma`, `proforma_detalle` | Cotizaciones | Estado `Pendiente` o `Finalizada` |
| `proveedor`, `pedido`, `pedido_detalle` | Reabastecimiento | Estado `solicitado` o `recibido` |
| `empleado` | Expediente | Dar de baja marca `activo = false` y la fecha de salida |
| `planilla`, `planilla_detalle` | Planillas | Estado `borrador` o `aprobada`. No puede haber dos del mismo período |
| `gasto`, `categoria_gasto` | Costos | `recurrente` = se repite cada mes; `id_planilla` = creado por una planilla |
| `usuario`, `rol`, `permiso`, `rol_permiso` | Accesos | La aplicación no puede leer `clave_hash` |
| `sesion` | Sesiones abiertas | Guarda la huella del token, no el token |
| `auditoria` | Bitácora | No admite cambios ni borrados |
| `respaldo` | Historial de respaldos | Lo escribe el contenedor de respaldos |
| `migracion` | Migraciones aplicadas | |

Los montos usan `NUMERIC(14,2)`, así que no hay errores de redondeo de punto flotante. La zona horaria es `America/Managua`.

## Funciones

La aplicación no puede escribir en facturas, proformas, usuarios, roles ni auditoría. Lo hace con estas funciones, que validan el permiso antes de actuar.

| Función | Permiso | Qué hace |
|---|---|---|
| `fn_login` | — | Valida la contraseña y devuelve el token y los permisos |
| `fn_cerrar_sesion` | Sesión | Elimina la sesión |
| `fn_cambiar_mi_clave` | Sesión | Cambia la contraseña propia y cierra sus otras sesiones |
| `fn_requiere_configuracion`, `fn_configuracion_inicial` | — | Primer administrador. Solo funciona si no existe ningún usuario |
| `fn_guardar_usuario`, `fn_guardar_rol`, `fn_eliminar_rol` | `usuarios.gestionar` | Administran accesos |
| `fn_registrar_venta` | `ventas.crear` | Factura y descuenta existencias |
| `fn_registrar_proforma` | `proformas.gestionar` | Guarda una cotización |
| `fn_completar_proforma` | `ventas.crear` | Convierte la proforma en factura con los precios cotizados |
| `fn_pagar_credito` | `ventas.creditos` | Marca una factura a crédito como pagada |
| `fn_recibir_pedido` | `pedidos.gestionar` | Suma las unidades al inventario |
| `fn_aprobar_planilla` | `planilla.aprobar` | Congela la planilla y registra su costo |
| `fn_generar_recurrentes` | `costos.gestionar` | Copia los costos mensuales al mes indicado |

Las funciones que empiezan con `_` son internas y la aplicación no puede llamarlas.

## Roles de PostgreSQL

| Rol | Uso |
|---|---|
| `postgres` | Superusuario. Solo lo usan los scripts de instalación y respaldo, dentro de los contenedores |
| `<base>_dueno` | Dueño de las tablas. No puede iniciar sesión |
| `<base>_app` | El que usa la aplicación. Privilegios mínimos definidos en `permisos.sql` |

## Migraciones

| Archivo | Contenido |
|---|---|
| `001_esquema.sql` | Tablas |
| `002_datos_iniciales.sql` | Permisos, roles base, tramos de IR y categorías de costo |
| `003_operaciones.sql` | Funciones |
| `004_seguridad.sql` | Auditoría automática y seguridad por filas |

`provisionar.sh` aplica las pendientes en orden. Cada una se ejecuta en una transacción junto con su registro en `migracion`: se aplica completa o no se aplica. Después vuelve a aplicar `permisos.sql`.

**Nunca modifique una migración ya entregada a un cliente**: agregue otra con el número siguiente. Vea [Desarrollo](09-desarrollo.md#cambiar-la-base-de-datos).
