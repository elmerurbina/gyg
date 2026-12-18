# 5. Servidor en la nube, paso a paso

[← Índice](README.md)

Para el equipo de CodeTree. Un solo servidor atiende a varios negocios, cada uno con su base de datos aislada.

## Antes de empezar

- Un servidor Linux con Docker Engine, el complemento Compose, `bash` y `openssl`.
- Un nombre de dominio que apunte al servidor (recomendado) o una IP fija.
- La carpeta `infraestructura` del proyecto en el servidor.

## Paso 1. Configurar

En `infraestructura/nube`:

```bash
cp .env.example .env
chmod 600 .env
openssl rand -hex 24      # copie el resultado en CLAVE_SUPERUSUARIO
nano .env
```

| Variable | Significado | Valor inicial |
|---|---|---|
| `DOMINIO` | Nombre o IP que usarán los clientes. Debe ser exacto: la aplicación lo verifica | — |
| `PUERTO` | Puerto público | `5432` |
| `CLAVE_SUPERUSUARIO` | Clave interna | — |
| `RESPALDO_CADA_HORAS` | Frecuencia de respaldos | `6` |
| `RESPALDO_DIAS` | Días que se conservan | `30` |
| `RESPALDO_MESES` | Respaldos mensuales que se conservan | `12` |
| `CONEXIONES_MAXIMAS` | Conexiones de todo el servidor (opcional) | `400` |

Cada negocio puede abrir hasta 40 conexiones y cada aplicación abierta usa 8 como máximo.

## Paso 2. Encender

```bash
docker compose up -d
docker compose ps
```

`db` debe aparecer como *healthy* y `respaldos` como *Up*. `certificados` termina solo: es normal que no siga en ejecución.

## Paso 3. Abrir el firewall

Permita solo SSH y el puerto configurado. Docker publica sus puertos por encima de algunas reglas de `ufw`, así que use el firewall del proveedor de la nube y compruébelo desde fuera.

## Paso 4. Crear un negocio

```bash
./negocios.sh crear "Pulpería Los Ángeles"
```

Se crea un código (por ejemplo `neg_4f74e302`), su base, su usuario y el archivo `conexiones/neg_4f74e302.json`.

## Paso 5. Entregar al cliente

1. Envíe el archivo por un medio seguro y la carpeta del programa.
2. El cliente abre Negocio+, pulsa **Importar archivo...**, elige el archivo y pulsa **Probar y guardar**.
3. Crea su negocio y su administrador. **Hágalo con el cliente el mismo día**: hasta entonces, quien tenga el archivo puede crear el primer administrador.
4. Borre las copias del archivo que hayan quedado en correos o chats.

## Administrar negocios

| Comando | Qué hace |
|---|---|
| `./negocios.sh listar` | Código, estado y nombre |
| `./negocios.sh suspender <codigo>` | Impide el acceso y cierra las conexiones. No borra datos |
| `./negocios.sh reactivar <codigo>` | Devuelve el acceso |
| `./negocios.sh actualizar` | Aplica las migraciones pendientes a todos |
| `./negocios.sh respaldar` | Respalda todos ahora |
| `./negocios.sh restaurar <codigo> <archivo.dump>` | Restaura uno, conservando la base anterior con otro nombre |

## Pasar un negocio de local a la nube

1. En el equipo del cliente, cierre Negocio+ y ejecute `herramientas.ps1 respaldar`.
2. Copie al servidor el `.dump` más reciente.
3. Cree el negocio y restaure el respaldo en él:

   ```bash
   ./negocios.sh crear "Nombre del negocio"
   ./negocios.sh restaurar neg_xxxxxxxx /ruta/negocioplus-AAAAMMDD-HHMMSS.dump
   ```

4. En el equipo del cliente, elija **Cambiar conexión al servidor** en el inicio de sesión e importe el archivo nuevo.
5. Compruebe las últimas facturas. Los usuarios y contraseñas son los mismos.
6. Apague el servidor local para que nadie siga registrando ahí, pero conserve sus datos un tiempo:

   ```powershell
   docker compose stop
   ```

## Actualizar el servidor

```bash
./negocios.sh respaldar
git pull                     # o copie la versión nueva de la carpeta infraestructura
docker compose up -d --build
./negocios.sh actualizar
```

Después entregue la versión nueva de la aplicación.

## Certificado

El servidor usa una autoridad certificadora propia, incluida en cada archivo de conexión. El certificado dura 825 días y se emite de nuevo si faltan menos de 60 días o si cambió `DOMINIO`, pero **solo cuando se ejecuta**:

```bash
docker compose up -d
docker compose restart db
```

Hágalo al menos una vez al mes; el segundo comando interrumpe el servicio unos segundos. Para ver el vencimiento:

```bash
docker compose exec db openssl x509 -noout -enddate -in /certs/servidor.crt
```

Si cambia `DOMINIO`, los clientes deben escribir el nombre nuevo en *Servidor*. El certificado de sus archivos sigue sirviendo mientras no se borre el volumen `ca`.

## Antes de atender clientes reales

- [ ] Firewall comprobado desde fuera.
- [ ] Respaldos copiados cada día a otro proveedor o servidor ([cómo hacerlo](07-respaldos-y-mantenimiento.md#copiar-fuera-del-servidor)).
- [ ] Copia de `.env` y de los volúmenes `ca` y `certs` en un lugar seguro.
- [ ] Una restauración de prueba realizada.
- [ ] Aviso automático si el servidor se cae o se llena el disco. El proyecto no lo incluye.
- [ ] Sistema operativo con actualizaciones de seguridad automáticas.
