# 3. Seguridad, roles y auditoría

[← Índice](README.md)

## Capas de protección

```mermaid
flowchart TD
    A["1. Conexión<br/>clave propia de cada negocio; TLS verificado en la nube"] --> B["2. Aislamiento<br/>una base y un usuario por negocio"]
    B --> C["3. Sesión<br/>usuario, contraseña y token"]
    C --> D["4. Permisos<br/>seguridad por filas y funciones"]
    D --> E["5. Auditoría<br/>registro automático que no se puede modificar"]
```

Ocultar un botón es solo comodidad. Quien autoriza cada lectura y cada cambio es PostgreSQL, a partir del token de la sesión.

## Contraseñas y sesiones

| Regla | Valor |
|---|---|
| Largo de la contraseña | De 8 caracteres a 72 bytes |
| Almacenamiento | bcrypt, costo 11. No se puede recuperar, solo restablecer |
| Bloqueo | 5 intentos fallidos → 15 minutos |
| Duración de la sesión | 16 horas |
| Contraseña puesta por un administrador | Es temporal: se cambia al entrar |
| Al cambiar la contraseña | Se cierran las demás sesiones de ese usuario |
| Al desactivar un usuario | Se cierran sus sesiones. La pantalla abierta lo nota en 5 minutos como máximo, pero la base rechaza sus operaciones de inmediato |

Siempre debe quedar al menos un administrador activo: el sistema impide desactivar al último.

## Permisos

| Código | Permite |
|---|---|
| `inventario.ver` | Ver productos y existencias |
| `inventario.editar` | Crear, modificar y eliminar productos y categorías |
| `ventas.ver` | Ver historial de facturas |
| `ventas.crear` | Registrar ventas |
| `ventas.creditos` | Marcar créditos como pagados |
| `proformas.gestionar` | Crear y consultar proformas |
| `pedidos.ver` | Ver pedidos y proveedores |
| `pedidos.gestionar` | Crear y recibir pedidos, administrar proveedores |
| `clientes.ver` | Ver clientes y sus créditos |
| `clientes.editar` | Crear y modificar clientes |
| `costos.ver` | Ver costos y gastos |
| `costos.gestionar` | Registrar, modificar y eliminar costos |
| `empleados.ver` | Ver empleados y salarios |
| `empleados.gestionar` | Crear, modificar y dar de baja empleados |
| `planilla.ver` | Ver planillas |
| `planilla.gestionar` | Generar y editar planillas en borrador |
| `planilla.aprobar` | Aprobar planillas y registrar su costo |
| `contabilidad.ver` | Ver reportes contables |
| `graficos.ver` | Ver reportes gráficos |
| `usuarios.gestionar` | Administrar usuarios, roles y permisos |
| `auditoria.ver` | Consultar la bitácora |
| `configuracion.editar` | Cambiar nombre, logo y datos del negocio |

## Roles incluidos

E = ver y modificar, V = solo ver, — = el módulo no aparece.

| Módulo | Administrador | Gerente | Cajero | Bodeguero | Contador |
|---|:---:|:---:|:---:|:---:|:---:|
| Inicio | V | V | V | V | V |
| Ventas | E | E | E | — | — |
| Facturas | E | E | V | — | V |
| Proformas | E | E | E | — | — |
| Inventario | E | E | V | E | — |
| Pedidos | E | E | — | E | — |
| Clientes | E | E | E | — | V |
| Costos | E | E | — | — | E |
| Empleados | E | E | — | — | V |
| Planilla | E | E | — | — | E, sin aprobar |
| Contabilidad | V | V | — | — | V |
| Gráficos | V | V | — | — | V |
| Usuarios y roles | E | — | — | — | — |
| Auditoría | V | — | — | — | — |
| Mi negocio | E | E | — | — | — |

- El **cajero** puede vender a crédito, pero no marcar un crédito como pagado. Si debe cobrar créditos, agregue ese permiso a su rol.
- El **contador** prepara la planilla y otra persona la aprueba.
- El rol **Administrador** no se puede modificar. Los demás se editan en *Usuarios y roles*.
- Nadie puede otorgar permisos que no tiene, ni administrar a quien tiene más permisos.

## Auditoría

Se registra con disparadores de la base, no desde la aplicación. Por eso también quedan los cambios hechos directamente en la base, con el usuario `sistema`.

| Acción | Cuándo |
|---|---|
| `CREAR`, `MODIFICAR`, `ELIMINAR` | Cambios en negocio, IR, roles, usuarios, categorías, productos, clientes, proformas, facturas, proveedores, pedidos, empleados, planillas y costos |
| `LOGIN`, `LOGOUT` | Entradas y salidas |
| `LOGIN FALLIDO`, `LOGIN BLOQUEADO` | Intentos rechazados, con el nombre del equipo |
| `CAMBIO DE CLAVE`, `CLAVE RESTABLECIDA` | Contraseñas (nunca se guarda su valor) |

En las modificaciones se guarda el valor anterior y el nuevo, solo de los campos que cambiaron. Las líneas de las facturas, proformas y pedidos no se auditan aparte.

La bitácora rechaza modificaciones y borrados, incluso del dueño de las tablas. El límite real es quien administre el servidor: un superusuario de PostgreSQL puede quitar esa protección. Por eso conviene limitar quién tiene acceso al servidor y conservar respaldos fuera de él.

## Aislamiento en la nube

- Cada negocio tiene base, usuario y contraseña propios. Su usuario no tiene permiso ni siquiera de conectarse a las otras bases.
- El servidor rechaza conexiones sin cifrar y nunca acepta al superusuario por la red.
- La aplicación verifica el certificado **y el nombre** del servidor, para no entregar la clave a un impostor.

## Archivos que contienen claves

| Archivo | Dónde | Cuidado |
|---|---|---|
| `.env` | `infraestructura/local` y `nube` | Claves del servidor. No se sube a Git. Guarde una copia segura |
| `conexion-local.json` | `infraestructura/local` | Clave de la base local. Solo lo puede leer el usuario que instaló |
| `conexiones/*.json` | `infraestructura/nube` | Acceso de cada cliente. Entréguelo por un medio seguro, no por un grupo de chat |
| `conexion.dat` | `%APPDATA%\NegocioPlus` | Cifrado con la cuenta de Windows; no sirve en otro equipo |
| Respaldos `.dump` | Carpeta de respaldos | **No están cifrados**: contienen todos los datos del negocio |

El archivo de conexión por sí solo no da acceso a los datos: además hace falta un usuario y una contraseña de Negocio+. Antes de iniciar sesión solo se ven los datos de la tabla `negocio` (nombre, logo, datos de contacto y parámetros de planilla), la tabla del IR y la lista de permisos.

## Datos que salen del equipo

Al leer el código de barras de un producto nuevo, la aplicación consulta OpenFoodFacts para sugerir el nombre. Envía **solo el código de barras**. Si no hay internet, se llena a mano.

## Lista de verificación

- [ ] Cada persona tiene su propio usuario.
- [ ] Solo quien lo necesita tiene rol Administrador, y hay al menos dos.
- [ ] Los usuarios de quienes ya no trabajan están desactivados.
- [ ] Los respaldos se copian a otro disco o servicio cifrado.
- [ ] Windows tiene contraseña y bloqueo de pantalla.
- [ ] Alguien revisa la auditoría cada cierto tiempo.
