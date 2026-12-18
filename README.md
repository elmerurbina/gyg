# Negocio+

Sistema de escritorio (Windows, .NET 10) para administrar un negocio: ventas, inventario, costos, empleados, planilla y contabilidad. Desarrollado por CodeTree.

**Documentación completa:** [docs](docs/README.md)

| Módulo | Qué hace |
|---|---|
| Ventas, Facturas, Proformas | Punto de venta de contado o a crédito, reimpresión en PDF, cobro de créditos |
| Inventario, Pedidos, Clientes | Existencias, lector de código de barras, reabastecimiento, proveedores, saldos |
| Costos | Gastos por categoría, pendientes de pago, gastos mensuales, costo de lo vendido y planilla |
| Empleados, Planilla | Expediente y planilla quincenal o mensual con INSS, IR, INATEC y provisiones; colillas en PDF |
| Contabilidad, Gráficos | Estado de resultados, balance, libro diario, flujo de caja |
| Usuarios y roles | Roles con permisos por módulo (RBAC) |
| Auditoría | Bitácora inalterable: quién cambió qué, cuándo, valor anterior y nuevo |
| Mi negocio | Nombre, logo, datos fiscales y textos; se aplican en todas las pantallas y documentos |

## Instalación local (servidor en el equipo del cliente)

1. Instale Docker Desktop y ábralo.
2. En `infraestructura/local`:
   ```powershell
   powershell -ExecutionPolicy Bypass -File instalar.ps1
   ```
   Crea PostgreSQL 18 en el puerto 5440 (solo accesible desde ese equipo), genera claves aleatorias y activa los respaldos. Opciones: `-Puerto`, `-CarpetaRespaldos`.
3. Abra Negocio+, elija **Importar archivo...** y seleccione `conexion-local.json`.
4. Escriba el nombre del negocio y cree el primer administrador.

Para actualizar, ejecute `instalar.ps1` otra vez: conserva datos y claves, y aplica las migraciones pendientes.

### Respaldos

Cada 12 horas, en `Documentos\RespaldosNegocioPlus` (14 días de diarios y 12 mensuales, con suma SHA-256). La pantalla de inicio avisa si pasan 48 horas sin respaldo. **Copie esa carpeta a otro disco o a la nube**: un respaldo en el mismo disco no protege si el disco falla. Guarde también el archivo `.env`.

```powershell
.\herramientas.ps1 respaldar
.\herramientas.ps1 restaurar -Archivo C:\ruta\respaldo.dump
.\herramientas.ps1 estado
```

Restaurar valida el archivo primero y conserva la base anterior con otro nombre.

### Traer los datos del sistema anterior

Solo en una instalación nueva. Genere un respaldo completo de la base anterior (no se modifica) con `pg_dump -U postgres -f anterior.sql sacuanjoche` y ejecute `.\herramientas.ps1 importar -Archivo C:\ruta\anterior.sql`. No se importan usuarios, contraseñas ni los PDF guardados (los documentos se generan desde los datos). El sistema anterior descontaba el stock dos veces por venta: **haga un conteo físico después de importar**.

## Nube (servidor de CodeTree)

En el servidor, dentro de `infraestructura/nube`:

```bash
cp .env.example .env            # complete DOMINIO y CLAVE_SUPERUSUARIO
docker compose up -d
./negocios.sh crear "Nombre del negocio"
```

El último comando crea una base aislada y un archivo en `conexiones/` que se entrega al cliente por un medio seguro; contiene su clave. Otros: `listar`, `actualizar`, `suspender`, `reactivar`, `respaldar`, `restaurar`.

- Cada negocio tiene **su propia base de datos y su propio usuario**; no puede conectarse a las demás.
- Solo se aceptan conexiones TLS, y la aplicación verifica el certificado del servidor.
- El superusuario no puede entrar por red.
- Para pasar un cliente de local a nube: `negocios.sh crear` y luego `negocios.sh restaurar <codigo> <respaldo.dump>`.

Antes de producción: abra en el firewall solo el puerto configurado y copie los respaldos fuera del servidor.

## Seguridad

Los permisos, la auditoría y los cálculos de venta se aplican **dentro de PostgreSQL** (seguridad a nivel de fila y funciones), no solo en la interfaz. Las contraseñas se guardan con bcrypt; cinco intentos fallidos bloquean al usuario 15 minutos. El archivo de conexión del equipo se cifra con la cuenta de Windows.

## Planilla

Parámetros por defecto: INSS laboral 7 %, patronal 21.5 % (22.5 % desde 50 empleados), INATEC 2 % y la tabla progresiva del IR. Se editan en **Mi negocio**. Las horas extra y otros ingresos se gravan como renta no recurrente. Confirme los parámetros con su contador antes del primer pago.

## Desarrollo

```powershell
dotnet build GyG.sln
dotnet publish GyG -c Release -r win-x64 --self-contained -o publicacion
dotnet test
```

| Carpeta | Contenido |
|---|---|
| `GyG/Presentacion` | Pantallas (`Ui.cs` contiene la paleta y los controles comunes) |
| `GyG/Negocio` | Sesión, cálculos y PDF |
| `GyG/Datos` | Conexión y consultas |
| `infraestructura/comun` | Migraciones SQL y scripts; los cambios de esquema van en un archivo nuevo numerado |

Las pruebas con base de datos se omiten salvo que defina `NEGOCIOPLUS_PRUEBAS` (ruta de un archivo de conexión a una base cuyo nombre contenga "prueba") y, para la nube, `NEGOCIOPLUS_PRUEBAS_NUBE`. `NEGOCIOPLUS_CAPTURAS` guarda una imagen de cada pantalla.

El logo se genera con `python GyG/Resources/generar_logo.py`.
