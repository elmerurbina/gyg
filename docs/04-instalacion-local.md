# 4. Instalación local, paso a paso

[← Índice](README.md)

Para negocios que guardan sus datos en su propio equipo. Al terminar tendrá la base de datos encendida, los respaldos automáticos activos y Negocio+ abierto.

¿Va a instalarlo donde un cliente, con respaldos en Drive o sin Docker? Use la [guía completa](12-instalacion-en-cliente.md).

## Antes de empezar

- Windows 10 u 11 de 64 bits. Para Docker Desktop se recomiendan 8 GB de memoria o más.
- Internet durante la instalación. Después no hace falta.
- La carpeta `infraestructura` del proyecto, copiada en un lugar **permanente** (por ejemplo `C:\NegocioPlus\infraestructura`).
- La carpeta del programa (`publicacion`), que se genera como indica [Desarrollo](09-desarrollo.md#publicar-una-versión).

> No mueva ni borre la carpeta `infraestructura` después de instalar. Ahí quedan las claves del servidor.

## Paso 1. Instalar Docker Desktop

1. Descárguelo de <https://www.docker.com/products/docker-desktop> e instálelo. Si lo pide, reinicie el equipo.
2. Ábralo y espere a que indique que está en ejecución.
3. En *Settings → General*, active **Start Docker Desktop when you sign in**. Así el servidor enciende con Windows.

Docker Desktop tiene sus propias condiciones de licencia para empresas grandes; revíselas en su sitio.

## Paso 2. Instalar el servidor

1. En el Explorador, abra `infraestructura\local`.
2. Escriba `powershell` en la barra de direcciones y presione Enter.
3. Ejecute:

   ```powershell
   powershell -ExecutionPolicy Bypass -File instalar.ps1
   ```

4. Espere el mensaje **"Servidor de Negocio+ listo."** La primera vez descarga PostgreSQL y puede tardar unos minutos.

Opciones, solo para la primera instalación:

| Opción | Para qué | Valor inicial |
|---|---|---|
| `-Puerto 5450` | Si el puerto está ocupado | `5440` |
| `-CarpetaRespaldos D:\Respaldos` | Guardar los respaldos en otro disco | `Documentos\RespaldosNegocioPlus` |

Se crean dos archivos con claves en esa carpeta: `.env` y `conexion-local.json`. **Guarde una copia de `.env` en un lugar seguro.**

## Paso 3. Conectar la aplicación

1. Copie la carpeta del programa al equipo y abra `NegocioPlus.exe`.
2. En la pantalla de conexión, pulse **Importar archivo...** y elija `infraestructura\local\conexion-local.json`.
3. Pulse **Probar y guardar**.

La conexión queda guardada y cifrada para ese usuario de Windows. Otro usuario de Windows del mismo equipo debe importarla también.

## Paso 4. Crear el negocio

Escriba el nombre del negocio, su nombre completo, el usuario administrador y una contraseña de al menos 8 caracteres. Pulse **Comenzar** e inicie sesión.

![Inicio de sesión](imagenes/00-inicio-de-sesion.png)

Siga con los [primeros pasos](06-primeros-pasos.md).

## Paso 5. Comprobar

- En **Inicio**, la tarjeta *Último respaldo* muestra la fecha de hoy. El primer respaldo se hace al instalar.
- En la carpeta de respaldos hay un archivo `.dump` dentro de `negocioplus`.
- Después de reiniciar el equipo, Negocio+ abre sin pedir la conexión.

## Usarlo en varios equipos

De fábrica, la base solo acepta conexiones del equipo donde está instalada. Para compartirla en la red del negocio:

1. En el equipo servidor, edite `infraestructura\local\.env` y cambie `DIRECCION=127.0.0.1` por `DIRECCION=0.0.0.0`.
2. Ejecute `instalar.ps1` otra vez.
3. En el Firewall de Windows, permita el puerto 5440 **solo para redes privadas**.
4. Asigne una IP fija al equipo servidor.
5. Copie `conexion-local.json` a cada equipo e impórtelo. Antes de guardar, cambie *Servidor* de `localhost` a la IP del equipo servidor.

> **Precaución:** en modo local la conexión no está cifrada. Use esta opción solo en una red privada y de confianza, nunca en una red para clientes ni a través de internet. Para varias sucursales, use la [nube](05-instalacion-nube.md).

El equipo servidor debe estar encendido para que los demás trabajen.

## Traer datos del sistema anterior

Solo en una instalación nueva, **antes** de registrar productos, clientes o ventas.

1. Respalde la base anterior. Este comando no la modifica:

   ```powershell
   pg_dump -U postgres -f anterior.sql sacuanjoche
   ```

2. En `infraestructura\local`, ejecute:

   ```powershell
   powershell -ExecutionPolicy Bypass -File herramientas.ps1 importar -Archivo C:\ruta\anterior.sql
   ```

3. Compare el resumen que aparece (productos, clientes, facturas y total) con el sistema anterior.
4. **Haga un conteo físico** y corrija las existencias: el sistema anterior las descontaba dos veces por venta.

Se importan productos, categorías, clientes, proveedores, facturas, proformas y pedidos. No se importan usuarios ni archivos PDF. El costo de las ventas antiguas se estima con el costo actual de cada producto.
