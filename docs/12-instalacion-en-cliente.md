# 12. Instalación en el equipo del cliente

[← Índice](README.md)

Guía completa para crear el servidor de base de datos y dejar Negocio+ funcionando en la computadora de un cliente. Hay dos opciones; **use solo una**.

| | Opción A: Docker | Opción B: PostgreSQL y pgAdmin |
|---|---|---|
| Respaldos | **Automáticos**, cada 12 horas | Manuales, desde pgAdmin |
| Copia en la nube (Drive) | **Automática** | Automática, pero solo de los respaldos que usted haga |
| El servidor enciende | Cuando el usuario inicia sesión en Windows | Con el equipo |
| Memoria | 8 GB o más | Adecuada para equipos con menos memoria |
| Crear la base | Un comando | Varios pasos a mano |
| Tarjeta *Último respaldo* en Inicio | Muestra la fecha | Siempre dice "Ninguno" |

**Recomendación:** use la opción A. Elija la B solo si el equipo no puede ejecutar Docker, y acuerde por escrito quién hará los respaldos.

**Recorrido:** [preparar el kit](#1-preparar-el-kit) → [opción A](#opción-a-docker-con-respaldos-en-la-nube) o [opción B](#opción-b-postgresql-con-pgadmin) → [instalar el programa](#instalar-el-programa) → [entrega](#lista-de-entrega).

---

## 1. Preparar el kit

Se hace en el equipo de desarrollo, antes de la visita. En PowerShell, desde la carpeta del proyecto (`gyg`):

```powershell
dotnet publish GyG -c Release -r win-x64 --self-contained -o C:\KitNegocioPlus\programa
```

```powershell
robocopy infraestructura C:\KitNegocioPlus\infraestructura /E /XD nube respaldos conexiones /XF .env conexion-local.json 1-usuarios.sql 2-base.sql 3-despues-de-restaurar.sql actualizar.sql
```

El segundo comando deja fuera las claves de su equipo. Cada cliente debe tener las suyas.

Copie `C:\KitNegocioPlus` a una memoria USB. El cliente no necesita instalar .NET.

## 2. Copiar el kit al cliente

1. Inicie sesión con **el usuario de Windows que usará Negocio+**. La conexión y las claves quedan ligadas a ese usuario.
2. Cree la carpeta `C:\NegocioPlus` y copie dentro `programa` e `infraestructura`.

```text
C:\NegocioPlus
├── programa\NegocioPlus.exe
└── infraestructura
    ├── comun      (necesaria en las dos opciones)
    ├── local      (opción A)
    └── pgadmin    (opción B)
```

> No mueva ni borre `infraestructura` después de instalar.

---

# Opción A: Docker con respaldos en la nube

```mermaid
flowchart LR
    A[Negocio+] --> B[(PostgreSQL en Docker)]
    B -->|cada 12 horas| C[Carpeta de respaldos]
    C -->|Google Drive u OneDrive| D[Nube del cliente]
```

## A1. Revisar el equipo

- Windows 10 22H2 o Windows 11 23H2, o más nuevo, de 64 bits.
- 8 GB de memoria.
- Virtualización activa: *Administrador de tareas → Rendimiento → CPU → Virtualización: Habilitado*. Si no lo está, se activa en la BIOS/UEFI.
- Internet y una contraseña de administrador de Windows durante la instalación.

La lista de requisitos de Docker nombra las ediciones Pro, Enterprise y Education. En Windows Home, pruebe que Docker inicie antes de seguir.

**Licencia:** Docker Desktop es gratis para negocios con menos de 250 empleados **y** menos de 10 millones de dólares de ingresos al año. Las entidades de gobierno necesitan una suscripción de pago.

## A2. Instalar Docker Desktop

1. Abra PowerShell **como administrador** y ejecute:

   ```powershell
   wsl --install --no-distribution
   ```

   Si WSL ya estaba instalado, actualícelo con `wsl --update`.

2. Reinicie el equipo si lo pide.
3. Descargue Docker Desktop de <https://www.docker.com/products/docker-desktop> e instálelo con **Use WSL 2 instead of Hyper-V** seleccionado.
4. Abra Docker Desktop y espere a que indique que está en ejecución.
5. En *Settings → General*, active **Start Docker Desktop when you sign in**.

## A3. Preparar la carpeta de la nube

Use la cuenta **del cliente**, nunca la suya. Los respaldos contienen todos los datos del negocio y no están cifrados: active la verificación en dos pasos y no comparta la carpeta.

**Con Google Drive**

1. Instale Google Drive para ordenadores desde <https://www.google.com/drive/download/> e inicie sesión.
2. En el icono de Drive, junto al reloj: *Configuración → Preferencias → Carpetas de Drive*.
3. En *Opciones de sincronización de Mi unidad*, elija **Replicar archivos**. Con la otra opción, los archivos están en una unidad virtual que Docker puede no ver.
4. Anote la ruta de la carpeta **Mi unidad** en el Explorador. Suele ser `C:\Users\<usuario>\Mi unidad` o `My Drive`.
5. Deje activo *Configuración avanzada → Abrir Google Drive cuando inicies sesión en tu ordenador*.

**Con OneDrive**

Ya viene con Windows. Compruebe que el icono de la nube, junto al reloj, tenga la sesión iniciada.

## A4. Crear el servidor

1. En el Explorador, abra `C:\NegocioPlus\infraestructura\local`.
2. Escriba `powershell` en la barra de direcciones y presione Enter.
3. Ejecute **uno** de estos comandos.

   Con Google Drive (corrija la ruta si la suya es distinta):

   ```powershell
   powershell -ExecutionPolicy Bypass -File instalar.ps1 -CarpetaRespaldos "$env:USERPROFILE\Mi unidad\RespaldosNegocioPlus"
   ```

   Con OneDrive:

   ```powershell
   powershell -ExecutionPolicy Bypass -File instalar.ps1 -CarpetaRespaldos "$env:OneDrive\RespaldosNegocioPlus"
   ```

4. Espere el mensaje **"Servidor de Negocio+ listo."** La primera vez descarga PostgreSQL y puede tardar varios minutos.

El instalador crea la base `negocioplus`, las tablas, los permisos, claves al azar y el archivo `conexion-local.json`. También hace el primer respaldo.

Si el puerto 5440 está ocupado, agregue `-Puerto 5450`. `-Puerto` y `-CarpetaRespaldos` solo tienen efecto en la primera instalación.

## A5. Comprobar el servidor y la nube

1. Vea el estado:

   ```powershell
   powershell -ExecutionPolicy Bypass -File herramientas.ps1 estado
   ```

   Lo correcto: `db` y `respaldos` en **Up**, y `preparar` en **Exited (0)**.

2. Haga un respaldo ahora:

   ```powershell
   powershell -ExecutionPolicy Bypass -File herramientas.ps1 respaldar
   ```

3. En la carpeta elegida, abra `RespaldosNegocioPlus\negocioplus`. Debe haber un archivo `.dump` con la hora actual.
4. Entre a <https://drive.google.com> o <https://onedrive.live.com> **desde otro equipo o el teléfono** y confirme que el mismo archivo está ahí. Sin esta prueba no dé por hecha la copia en la nube.

**Cómo trabaja:** si el último respaldo tiene más de 12 horas, se hace otro. Se conservan 14 días y además uno por mes durante 12 meses. Los viejos se borran de la carpeta, y ese borrado también puede llegar a la nube. Docker, internet y la aplicación de Drive deben estar funcionando.

## A6. Guardar las claves

Guarde una copia de `infraestructura\local\.env` en el gestor de contraseñas del cliente o en una USB guardada bajo llave. **No la ponga en la misma carpeta de Drive que los respaldos.**

Siga en [Instalar el programa](#instalar-el-programa).

## Si el servidor ya estaba instalado

Para mandar a la nube los respaldos de una instalación existente:

1. Prepare la carpeta como en [A3](#a3-preparar-la-carpeta-de-la-nube).
2. Abra `infraestructura\local\.env` con el Bloc de notas y cambie solo esta línea, con barras `/` y sin comillas:

   ```text
   CARPETA_RESPALDOS=C:/Users/Maria/Mi unidad/RespaldosNegocioPlus
   ```

3. Ejecute `instalar.ps1` otra vez. Conserva los datos y las claves.
4. Haga la prueba de [A5](#a5-comprobar-el-servidor-y-la-nube). Los respaldos anteriores siguen en la carpeta vieja; cópielos si los quiere en la nube.

## Restaurar un respaldo (opción A)

Cierre Negocio+ en todos los equipos. En `infraestructura\local`:

```powershell
powershell -ExecutionPolicy Bypass -File herramientas.ps1 restaurar -Archivo "C:\ruta\negocioplus-20260101-120000.dump"
```

La base actual no se borra: queda guardada con otro nombre. Si el equipo se dañó, instale el servidor en el nuevo (A1 a A5), descargue el último `.dump` de la nube y ejecute este mismo comando. Más detalles en [Respaldos y mantenimiento](07-respaldos-y-mantenimiento.md#restaurar).

---

# Opción B: PostgreSQL con pgAdmin

## B1. Instalar PostgreSQL 18

1. Descargue el instalador de Windows desde <https://www.postgresql.org/download/windows/> y ejecútelo como administrador.
2. Deje marcados **PostgreSQL Server**, **pgAdmin 4** y **Command Line Tools**. Stack Builder no hace falta.
3. Escriba una contraseña fuerte para el usuario `postgres` y guárdela en el gestor de contraseñas. Es la clave maestra del servidor y no se usa en Negocio+.
4. Deje el puerto **5432**. Si propone otro, anótelo.
5. Termine la instalación. PostgreSQL queda como servicio y enciende con Windows.

## B2. Generar los archivos

1. En el Explorador, abra `C:\NegocioPlus\infraestructura\pgadmin`.
2. Escriba `powershell` en la barra de direcciones y presione Enter.
3. Ejecute (agregue `-Puerto` y el número si no es 5432):

   ```powershell
   powershell -ExecutionPolicy Bypass -File preparar-sql.ps1
   ```

| Archivo | Para qué |
|---|---|
| `1-usuarios.sql` | Crea los usuarios del servidor, con una clave al azar |
| `2-base.sql` | Crea las tablas, funciones, datos iniciales y permisos |
| `3-despues-de-restaurar.sql` | Solo se usa al restaurar un respaldo |
| `conexion-local.json` | Se importa en Negocio+ |

## B3. Crear los usuarios

1. Abra **pgAdmin 4**. En el panel izquierdo, abra *Servers → PostgreSQL 18* y escriba la contraseña de `postgres`.
2. Haga clic en la base **postgres** y abra *Tools → Query Tool*.
3. Pulse **Open File** (Ctrl+O) y elija `1-usuarios.sql`.
4. Pulse **Execute script** (F5). En *Messages* debe terminar sin errores.

## B4. Crear la base de datos

1. Clic derecho en *Databases → Create → Database...*
2. Pestaña **General**: en *Database* escriba `negocioplus` y en *Owner* elija `negocioplus_dueno`.
3. Pestaña **Definition**: en *Encoding* elija `UTF8` y en *Template* elija `template0`.
4. Pulse **Save**.

El nombre debe ser exactamente `negocioplus`.

## B5. Crear las tablas

1. Haga clic en la base **negocioplus**, no en `postgres`, y abra *Tools → Query Tool*. La pestaña debe decir `negocioplus`.
2. Abra `2-base.sql` y pulse **Execute script** (F5), sin texto seleccionado.
3. El resultado debe ser **Base de Negocio+ lista** y 4 migraciones, en esta versión.

Si aparece un error, no quedó nada a medias. Corrija la causa y ejecútelo otra vez.

## B6. Proteger las claves

Borre `1-usuarios.sql`: contiene la clave y ya no se necesita. Guarde una copia de `conexion-local.json` en el gestor de contraseñas o en una USB bajo llave.

Haga ahora los pasos de [Instalar el programa](#instalar-el-programa) y después vuelva a B7.

## B7. Hacer respaldos

Esta opción **no hace respaldos automáticos**. Acuerde una persona y una hora, por ejemplo cada día al cerrar.

1. Prepare una carpeta en Drive u OneDrive como en [A3](#a3-preparar-la-carpeta-de-la-nube), con el nombre `RespaldosNegocioPlus`.
2. En pgAdmin, clic derecho en la base **negocioplus** → **Backup...**
3. En *Filename*, elija esa carpeta y un nombre con la fecha, por ejemplo `negocioplus-2026-12-25.dump`.
4. En *Format*, elija **Custom**. Deje lo demás igual.
5. Pulse **Backup** y espere a que la pestaña *Processes* indique que terminó bien.
6. Confirme en la página de Drive u OneDrive que el archivo subió.

La tarjeta *Último respaldo* de Negocio+ seguirá en "Ninguno": solo registra los automáticos de Docker.

## Restaurar un respaldo (opción B)

1. Cierre Negocio+ en todos los equipos y las pestañas de *Query Tool*.
2. Clic derecho en la base **negocioplus** → *Properties...* y cambie el nombre a `negocioplus_anterior`. Así conserva los datos actuales. Si dice que está en uso, reinicie el servicio de PostgreSQL en *Servicios* de Windows.
3. Cree de nuevo la base `negocioplus` como en [B4](#b4-crear-la-base-de-datos). **No ejecute `2-base.sql`.**
4. Clic derecho en la base nueva → **Restore...**. En *Format* elija **Custom or tar**, en *Filename* el respaldo, y pulse **Restore**.
5. Con la base **negocioplus** seleccionada, ejecute `3-despues-de-restaurar.sql` en *Query Tool*.
6. Abra Negocio+ y revise las últimas ventas. Borre `negocioplus_anterior` solo cuando esté seguro.

En un equipo nuevo, haga primero B1, B2 y B3, y luego los pasos 3 a 6. Los respaldos de la opción A también sirven aquí.

---

# Instalar el programa

Igual para las dos opciones.

1. Abra `C:\NegocioPlus\programa`. Clic derecho en `NegocioPlus.exe` → *Enviar a → Escritorio (crear acceso directo)*. No saque el `.exe` de su carpeta.
2. Abra Negocio+. Windows puede mostrar un aviso porque el programa no está firmado. Si el archivo viene de su propio kit, pulse *Más información → Ejecutar de todas formas*.
3. En **Conexión al servidor de datos**, pulse **Importar archivo...** y elija:
   - Opción A: `C:\NegocioPlus\infraestructura\local\conexion-local.json`
   - Opción B: `C:\NegocioPlus\infraestructura\pgadmin\conexion-local.json`
4. Pulse **Probar y guardar**.
5. En **Bienvenido a Negocio+**, escriba el nombre del negocio, el nombre completo del dueño y el usuario administrador. **El cliente escribe su propia contraseña**, de al menos 8 caracteres.
6. Pulse **Comenzar** e inicie sesión.
7. Configure el logo, los datos de factura, los usuarios y los productos con los [Primeros pasos](06-primeros-pasos.md).

Si va a traer datos del sistema anterior, hágalo **antes** de registrar productos o ventas. Solo se puede con la opción A: vea [Traer datos del sistema anterior](04-instalacion-local.md#traer-datos-del-sistema-anterior).

## Más equipos en el mismo negocio

- **Opción A:** siga [Usarlo en varios equipos](04-instalacion-local.md#usarlo-en-varios-equipos).
- **Opción B:** se debe permitir la red local en `pg_hba.conf` y abrir el puerto 5432 en el firewall, solo para redes privadas. Esta guía no lo cubre; para varios equipos, prefiera la opción A.

## Lista de entrega

- [ ] Reinicié el equipo, inicié sesión en Windows y Negocio+ abrió sin pedir la conexión.
- [ ] Hice una venta de prueba y salió la factura.
- [ ] El respaldo de hoy está en la carpeta **y lo vi en la nube desde otro dispositivo**.
- [ ] La cuenta de Drive u OneDrive es del cliente y tiene verificación en dos pasos.
- [ ] Las claves están guardadas fuera del equipo (`.env` en la opción A; contraseña de `postgres` y `conexion-local.json` en la opción B).
- [ ] El cliente eligió su contraseña y yo no la conozco.
- [ ] Opción B: está escrito quién hace el respaldo y a qué hora.
- [ ] El cliente sabe a quién llamar si algo falla.

Cliente: ______________________  Técnico: ______________________  Fecha: ____________

## Actualizar a una versión nueva

1. Haga un respaldo y cierre Negocio+.
2. Reemplace la carpeta `programa` y las carpetas `comun`, `local` y `pgadmin` por las del kit nuevo, **sin borrar** `.env` ni `conexion-local.json`.
3. Actualice la base:
   - **Opción A:** ejecute `instalar.ps1` otra vez. Aplica solo lo que falte.
   - **Opción B:** en *Query Tool*, sobre `negocioplus`, ejecute `SELECT max(nombre) FROM migracion;`. Si responde `004_...`, genere los cambios desde la 5 con el comando de abajo y ejecute `actualizar.sql` en esa misma base. Si dice que no hay migraciones, la base ya está al día.

   ```powershell
   powershell -ExecutionPolicy Bypass -File preparar-sql.ps1 -Desde 5
   ```

## Problemas comunes

| Qué pasa | Qué hacer |
|---|---|
| "Docker Desktop no está iniciado" | Ábralo, espere a que esté en ejecución y repita el comando |
| Docker no inicia | Revise la virtualización y ejecute `wsl --update` como administrador |
| Negocio+ no conecta después de reiniciar | Opción A: abra Docker Desktop. Opción B: en *Servicios*, inicie `postgresql-x64-18` |
| El respaldo está en la carpeta, pero no en la nube | Revise que Drive u OneDrive tenga la sesión iniciada, internet y espacio libre |
| No aparecen respaldos en la carpeta | Ejecute `herramientas.ps1 estado`. Confirme que la ruta existe y que *Mi unidad* usa **Replicar archivos** |
| "Ya existen datos... falta el archivo .env original" | Recupere el `.env` guardado en A6. No borre los datos |
| pgAdmin: `role "negocioplus_dueno" does not exist` | Falta ejecutar `1-usuarios.sql` (B3) |
| pgAdmin: `relation "migracion" already exists` | `2-base.sql` ya se había ejecutado. No hace falta repetirlo |
| "Los archivos ya existen" en `preparar-sql.ps1` | Ya se generaron. Repetirlo crearía una clave distinta a la del servidor |
| El administrador olvidó su contraseña | [Recuperar el acceso](07-respaldos-y-mantenimiento.md#recuperar-el-acceso-de-administrador). En la opción B, ejecute solo la instrucción `UPDATE` en *Query Tool* |

Más casos en [Solución de problemas](11-solucion-de-problemas.md).

## Nunca haga esto

- `docker compose down -v`: **borra todos los datos**.
- Desinstalar Docker o PostgreSQL sin un respaldo comprobado.
- Enviar `.env` o `conexion-local.json` por correo o WhatsApp.
- Usar las mismas claves o la misma cuenta de nube en dos clientes.
- Abrir el puerto de la base en el router hacia internet.
