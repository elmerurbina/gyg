# 7. Respaldos y mantenimiento

[← Índice](README.md)

Los comandos del servidor local se ejecutan en PowerShell, dentro de `infraestructura\local`. Los de la nube, en `infraestructura/nube`.

## Cómo funcionan los respaldos

| | Local | Nube |
|---|---|---|
| Frecuencia | Cada 12 horas | Cada 6 horas |
| Se conservan | 14 días | 30 días |
| Mensuales | 12 | 12 |
| Ubicación | `Documentos\RespaldosNegocioPlus` | Volumen `respaldos` |

- Cada 10 minutos se revisa si toca respaldar. Si el equipo estuvo apagado, se hace poco después de encenderlo.
- Cada archivo se comprueba al crearlo y lleva su suma SHA-256.
- Los respaldos viejos se borran solo después de uno nuevo correcto.
- La tarjeta *Último respaldo* de **Inicio** se pone amarilla si pasan 48 horas sin respaldo.

Un respaldo incluye todo: datos, usuarios, contraseñas cifradas, logo y auditoría.

## Copiar a otro lugar

Un respaldo en el mismo disco no sirve si el disco falla, lo roban o lo cifra un virus. Al menos una vez por semana, copie la carpeta a un disco externo que **no quede conectado**, o a un servicio en la nube con cuenta protegida.

Los archivos no están cifrados y contienen salarios y datos de clientes. Cifre el disco (por ejemplo con BitLocker) o comprímalos con contraseña.

### Copiar fuera del servidor

En la nube, este comando deja los respaldos en la carpeta `copia`, desde donde puede enviarlos a otro servidor:

```bash
docker compose cp respaldos:/respaldos ./copia
```

## Respaldar ahora

```powershell
powershell -ExecutionPolicy Bypass -File herramientas.ps1 respaldar
```

En la nube: `./negocios.sh respaldar`. Hágalo antes de actualizar o de un cambio grande.

## Restaurar

> Se pierde lo registrado después del respaldo. Haga primero un respaldo nuevo y avise a los usuarios.

1. Cierre Negocio+ en todos los equipos.
2. Ejecute, con la ruta del archivo:

   ```powershell
   powershell -ExecutionPolicy Bypass -File herramientas.ps1 restaurar -Archivo C:\ruta\negocioplus-20261218-140857.dump
   ```

3. Espere el mensaje **"Restaurado"** y compruebe los datos en la aplicación.

Si el archivo está dañado, no se modifica nada. Si todo sale bien, la base anterior **no se borra**: queda como `negocioplus_previa_<fecha>`.

En la nube: `./negocios.sh restaurar <codigo> <archivo.dump>`.

### Borrar la base anterior

Cuando esté seguro de que ya no la necesita, búsquela:

```powershell
docker compose exec -u postgres db psql -At -c "SELECT datname FROM pg_database WHERE datname LIKE '%previa%'"
```

Y bórrela escribiendo su nombre exacto. **No se puede deshacer.**

```powershell
docker compose exec -u postgres db dropdb negocioplus_previa_AAAAMMDDHHMMSS
```

### Simulacro

Cada tres meses, restaure el último respaldo en otro equipo y revise que se abra. Un respaldo que nunca se ha probado no es una garantía.

## Cambiar de equipo

1. En el equipo viejo: `herramientas.ps1 respaldar`. Copie el `.dump` y su `.sha256` a una memoria.
2. En el equipo nuevo: siga la [instalación local](04-instalacion-local.md) hasta el paso 2.
3. Restaure el respaldo en el equipo nuevo.
4. Abra la aplicación e importe el `conexion-local.json` **del equipo nuevo**. No pedirá crear el negocio: ya viene en el respaldo.

Aquí no se necesita el `.env` anterior. Ese archivo solo hace falta para volver a usar los datos que ya están en el Docker del mismo equipo.

## Actualizar

1. Respalde.
2. Reemplace los archivos de `infraestructura`, **sin borrar `.env`**.
3. Ejecute `instalar.ps1`: conserva los datos y aplica lo pendiente.
4. Reemplace la carpeta del programa en cada equipo.

## Cambiar el puerto o la carpeta de respaldos

Después de instalar, las opciones `-Puerto` y `-CarpetaRespaldos` ya no tienen efecto. Edite `PUERTO` o `CARPETA_RESPALDOS` en `.env` (con barras `/`), ejecute `instalar.ps1` y, si cambió el puerto, importe de nuevo `conexion-local.json`.

## Recuperar el acceso de administrador

Si otra persona puede administrar usuarios, pídale que restablezca su contraseña en *Usuarios y roles*.

Si no queda nadie, ejecute esto en el servidor cambiando `admin` por el usuario y `Temporal2026` por otra contraseña:

```powershell
docker compose exec -u postgres db psql -d negocioplus -c "UPDATE usuario SET clave_hash = crypt('Temporal2026', gen_salt('bf', 11)), debe_cambiar_clave = TRUE, activo = TRUE, intentos_fallidos = 0, bloqueado_hasta = NULL WHERE username = 'admin'"
```

Debe responder `UPDATE 1`. Al entrar se pedirá una contraseña nueva. En la nube, use el código del negocio en lugar de `negocioplus`.

## Revisar el estado

```powershell
powershell -ExecutionPolicy Bypass -File herramientas.ps1 estado
```

`db` y `respaldos` deben estar en *Up*. `preparar` aparece como *Exited (0)*, y es correcto.

## Detener y encender

| Comando | Efecto |
|---|---|
| `docker compose stop` | Detiene el servidor. Conserva los datos |
| `docker compose start` | Lo enciende |
| `docker compose down` | Quita los contenedores. Conserva los datos |
| `docker compose down -v` | **Borra la base de datos para siempre** |

## Rutina recomendada

| Cada | Tarea |
|---|---|
| Día | Mirar la tarjeta *Último respaldo* |
| Semana | Copiar los respaldos a otro lugar |
| Mes | Revisar la auditoría y los usuarios activos; en la nube, renovar el [certificado](05-instalacion-nube.md#certificado) |
| Trimestre | Simulacro de restauración |
| Año | Confirmar con el contador los parámetros de planilla e IR |
