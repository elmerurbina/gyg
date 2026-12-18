# 9. Desarrollo

[← Índice](README.md)

## Requisitos

- Windows 10 u 11
- SDK de .NET 10
- Docker Desktop
- Visual Studio, Rider o VS Code

## Preparar el entorno

1. Clone el repositorio y compile:

   ```powershell
   dotnet build GyG.sln
   ```

2. Instale el servidor local siguiendo la [guía](04-instalacion-local.md).
3. Ejecute la aplicación:

   ```powershell
   dotnet run --project GyG
   ```

Para usar otra conexión sin tocar la habitual, defina la carpeta de configuración:

```powershell
$env:NEGOCIOPLUS_CONFIG_DIR = "C:\temp\negocioplus-dev"
```

## Pruebas

```powershell
dotnet test GyG.sln
```

Sin configuración corren solo las pruebas de cálculo; las demás se omiten. Las que usan base de datos crean datos, así que **nunca las apunte a un negocio real**. Como protección, se niegan a correr si el nombre de la base no contiene `prueba`.

### Crear la base de pruebas

En `infraestructura/local`, con el servidor encendido:

```powershell
docker compose run --rm --entrypoint "sh /negocioplus/scripts/provisionar.sh np_prueba" preparar
```

Esto crea la base `np_prueba` y el usuario `np_prueba_app`, con la misma clave del servidor local. Copie `conexion-local.json` con otro nombre, cambie `base` a `np_prueba` y `usuario` a `np_prueba_app`, y ejecute:

```powershell
$env:NEGOCIOPLUS_PRUEBAS = "C:\ruta\conexion-pruebas.json"
dotnet test GyG.sln
```

| Variable | Uso |
|---|---|
| `NEGOCIOPLUS_PRUEBAS` | Archivo de conexión a la base de pruebas |
| `NEGOCIOPLUS_PRUEBAS_NUBE` | Archivo de conexión de un negocio de prueba en la nube; comprueba TLS y certificado |
| `NEGOCIOPLUS_CAPTURAS` | Carpeta donde guardar una imagen de cada pantalla |
| `NEGOCIOPLUS_CONFIG_DIR` | Carpeta de configuración alternativa de la aplicación |

| Archivo | Qué comprueba |
|---|---|
| `CalculosTests.cs` | Venta, IR, planilla, períodos y CSV |
| `IntegracionTests.cs` | Ventas, créditos, proformas, pedidos, planilla, costos, permisos, auditoría y reportes; que cada rol abra sus módulos; conexión a la nube |

## Publicar una versión

1. Cambie `<Version>` en `GyG/GyG.csproj`.
2. Ejecute las pruebas.
3. Genere el programa:

   ```powershell
   dotnet publish GyG -c Release -r win-x64 --self-contained -o publicacion
   ```

4. Entregue la carpeta `publicacion` **completa** (unos 125 MB). El ejecutable es `NegocioPlus.exe` y el equipo no necesita .NET.
5. Si hay migraciones nuevas, actualice **primero el servidor** y después la aplicación.

No hay instalador ni actualización automática: la carpeta se copia en cada equipo. No suba `publicacion` a Git.

## Reglas del código

- Los nombres, los mensajes y los comentarios van en español.
- Toda consulta pasa por `Db` y usa parámetros. Nunca concatene datos en el SQL.
- Para modificar un solo registro use `Db.EjecutarUno`. La seguridad por filas filtra sin avisar, y este método convierte "0 filas" en un error visible.
- Toda acción de pantalla que pueda fallar va dentro de `Ui.Intentar`, que muestra un mensaje claro.
- Los colores y controles salen de `Tema` y `Ui`.
- Los mensajes para el usuario se lanzan con `RAISE EXCEPTION` en SQL o `InvalidOperationException` en C#.
- La fórmula de la línea de venta existe en dos lugares (`ProductoCarrito` y `_linea_factura`) y debe ser idéntica. La pantalla muestra una; la base guarda la otra.

## Recetas

### Cambiar la base de datos

1. Cree `infraestructura/comun/migraciones/005_descripcion.sql`. No incluya `BEGIN` ni `COMMIT`: el script ya usa una transacción.
2. Si la tabla es nueva:
   - active la seguridad por filas y agregue sus políticas, como en `004_seguridad.sql`;
   - agregue el disparador `trg_auditoria`;
   - otorgue privilegios en `permisos.sql`, también sobre su secuencia.
3. Si la aplicación necesita el cambio, actualice `Conexion.MigracionRequerida`.
4. Aplique el cambio con `instalar.ps1` (local) o `./negocios.sh actualizar` (nube).

### Agregar un permiso

1. En una migración, insértelo en `permiso` y asígnelo en `rol_permiso`, al menos al rol con `es_sistema = true`.
2. Agregue la constante en la clase `Permisos` (`GyG/Negocio/Sesion.cs`).
3. Úselo en las políticas o en `_exigir(...)`. **Ese es el control real.**
4. Use `Sesion.Puede(...)` para mostrar u ocultar el botón.

### Agregar un módulo

1. Cree la vista en `GyG/Presentacion/Vistas`, heredando de `Vista`, y cargue los datos en `Cargar()`.
2. Agregue sus consultas en `Repositorios.cs`.
3. Regístrela en `MainForm.Modulos` con nombre, ícono (Segoe MDL2 Assets) y permisos.

Aparecerá en el menú de quien tenga el permiso, y la prueba `Cada_rol_abre_todos_sus_modulos_sin_errores` la incluirá.

### Agregar un documento PDF

Agregue un método en `GyG/Negocio/Documentos.cs`. `Crear` pone el logo y los datos del negocio; `Tabla`, `Fila`, `Totales`, `Firmas` y `Pie` arman el resto.
