# 1. Arquitectura

[← Índice](README.md)

Negocio+ es una aplicación de escritorio para Windows que se conecta directamente a una base de datos PostgreSQL. No hay un servidor web intermedio: **las reglas de seguridad y las operaciones críticas viven dentro de la base de datos**.

## Vista general

```mermaid
flowchart LR
    subgraph negocio["Negocio con servidor propio"]
        A1["Negocio+<br/>(Windows)"] -->|"localhost:5440"| D1[("PostgreSQL 18<br/>en Docker")]
        R1["Contenedor<br/>respaldos"] --> D1
        R1 --> F1["Documentos /<br/>RespaldosNegocioPlus"]
    end
    subgraph cliente["Negocio en la nube"]
        A2["Negocio+<br/>(Windows)"]
    end
    subgraph codetree["Servidor de CodeTree"]
        D2[("PostgreSQL 18<br/>una base por negocio")]
        R2["Contenedor<br/>respaldos"] --> D2
    end
    A2 -->|"TLS + certificado verificado"| D2
```

El programa es el mismo en los dos casos. Solo cambia el archivo de conexión que se importa la primera vez.

| | Local | Nube |
|---|---|---|
| Dónde están los datos | En el equipo del negocio | En el servidor de CodeTree |
| Necesita internet | No | Sí |
| Necesita Docker en el equipo | Sí | No |
| Cifrado de la conexión | No: no sale del equipo | TLS 1.2 o superior, obligatorio |
| Quién cuida los respaldos | El negocio | CodeTree |
| Instalación | [Guía local](04-instalacion-local.md) | [Guía de la nube](05-instalacion-nube.md) |

## Tecnologías

| Parte | Tecnología |
|---|---|
| Aplicación | C#, .NET 10, Windows Forms |
| Acceso a datos | Npgsql 9 y Dapper |
| Documentos PDF | PDFsharp / MigraDoc **6.2.4 (versión fija)** |
| Código de barras | ZXing.Net (lectura) y AForge (cámara) |
| Base de datos | PostgreSQL 18 con la extensión `pgcrypto` |
| Infraestructura | Docker Compose, scripts `sh`, `bash` y PowerShell |
| Pruebas | xUnit |

> **No actualice PDFsharp.** La 6.2.4 tiene licencia MIT. Desde la 6.5 la licencia es AGPL o comercial.

## Capas de la aplicación

```mermaid
flowchart TD
    P["Presentación<br/>ventanas y módulos"] --> N["Negocio<br/>sesión, cálculos, planilla, PDF"]
    P --> D["Datos<br/>consultas (DAO)"]
    N --> D
    D --> C["Conexion / Db<br/>abre la conexión y envía el token"]
    C --> PG[("PostgreSQL<br/>permisos, funciones, auditoría")]
```

| Carpeta | Contenido |
|---|---|
| `GyG/Program.cs` | Arranque: conexión → configuración inicial → inicio de sesión → ventana principal |
| `GyG/Presentacion` | `MainForm.cs` (menú y módulos), `Acceso.cs` (conexión, login, contraseña), `Ui.cs` (paleta y controles comunes) |
| `GyG/Presentacion/Vistas` | Los módulos, en un archivo por tema |
| `GyG/Negocio` | `Sesion.cs` (usuario, permisos y marca), `Calculos.cs` (carrito y planilla), `Documentos.cs` (PDF) |
| `GyG/Datos` | `Conexion.cs`, `Db.cs` y `Repositorios.cs` (todas las consultas) |
| `GyG/Entidades` | Clases de datos |
| `GyG/Utils` | Formato de moneda, fechas y CSV |
| `GyG.Tests` | Pruebas de cálculo, de integración y de pantallas |
| `infraestructura/comun` | Migraciones SQL, privilegios y scripts compartidos |
| `infraestructura/local` | Servidor en el equipo del cliente |
| `infraestructura/nube` | Servidor de CodeTree |

## Arranque

```mermaid
flowchart TD
    I([Abrir Negocio+]) --> Q1{"¿Hay conexión guardada<br/>y el servidor responde?"}
    Q1 -- No --> C["Pantalla de conexión"] --> Q1
    Q1 -- Sí --> Q2{"¿Existe algún usuario?"}
    Q2 -- No --> B["Configuración inicial:<br/>negocio y administrador"] --> L
    Q2 -- Sí --> L["Inicio de sesión"]
    L --> Q3{"¿Contraseña temporal?"}
    Q3 -- Sí --> K["Cambio obligatorio"] --> M
    Q3 -- No --> M["Ventana principal<br/>con los módulos permitidos"]
    M -- Cerrar sesión --> L
```

Antes del login la aplicación comprueba que la base tenga la última migración que necesita (`Conexion.MigracionRequerida`). Si no la tiene, pide actualizar el servidor.

## Cómo viaja una operación

Ejemplo: cobrar una venta.

```mermaid
sequenceDiagram
    actor V as Vendedor
    participant A as Negocio+
    participant B as PostgreSQL
    V->>A: Cobrar de contado
    A->>B: Abre conexión y envía el token de sesión
    A->>B: fn_registrar_venta(cliente, productos y cantidades)
    B->>B: ¿El token es válido y tiene ventas.crear?
    B->>B: Toma precio, descuento e IVA del inventario
    B->>B: Bloquea el producto, valida existencias y las descuenta
    B->>B: Guarda la factura y escribe la auditoría
    B-->>A: Número de factura
    A-->>V: Factura en PDF
```

Todo ocurre en una transacción: si un producto no alcanza, no se guarda nada. La aplicación solo envía qué productos y cuántos; **nunca decide el precio**.

## Decisiones de diseño

| Decisión | Motivo |
|---|---|
| Una base de datos por negocio | Un error en una consulta no puede mostrar datos de otro negocio, porque no están en la misma base. Además permite respaldar, restaurar o suspender a uno solo. |
| Permisos dentro de PostgreSQL | Aunque alguien se conecte con otro programa usando el archivo de conexión, los permisos se cumplen igual. |
| Ventas, pedidos y planilla como funciones | Validan, calculan y guardan en una sola transacción. |
| Los módulos se crean cada vez que se abren | Los datos siempre están al día. |
| PDF generados desde los datos | No se guardan archivos: cualquier documento se puede reimprimir. Como consecuencia, una factura antigua reimpresa usa el nombre y el logo actuales. |
| Migraciones numeradas | Cualquier instalación se actualiza repitiendo el mismo comando. |

## Identidad visual

| Color | Código | Uso |
|---|---|---|
| Azul | `#1257A8` | Acción principal, encabezados de tabla |
| Azul oscuro | `#0B3D78` | Menú y títulos |
| Verde | `#1E9E5A` | Guardar, cobrar, totales |
| Amarillo | `#F9C22E` | Eliminar, avisos, íconos |
| Amarillo claro | `#FEF4D3` | Filas que requieren atención |

Los colores están en la clase `Tema` de `GyG/Presentacion/Ui.cs`. El logo se genera con `GyG/Resources/generar_logo.py`.
