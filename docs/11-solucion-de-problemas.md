# 11. Solución de problemas y límites

[← Índice](README.md)

## Conexión

| Mensaje o síntoma | Causa probable | Qué hacer |
|---|---|---|
| *No hay conexión con el servidor de datos* | Docker apagado, o sin internet si usa la nube | Abra Docker Desktop, espere un minuto y reintente. En la nube, revise su internet |
| *El servidor rechazó el usuario o la contraseña de la conexión* | Archivo de conexión de otra instalación, o negocio suspendido | Importe de nuevo el archivo correcto |
| *El servidor tiene una versión anterior* | La aplicación es más nueva que la base | Ejecute `instalar.ps1`. En la nube, contacte a CodeTree |
| *La conexión a la nube requiere el certificado* | Los datos se escribieron a mano | Use **Importar archivo...** |
| Pide la conexión otra vez | Se abrió con otro usuario de Windows, o se dañó el archivo guardado | Importe de nuevo el archivo |

## Instalación

| Mensaje o síntoma | Qué hacer |
|---|---|
| *Docker Desktop no está instalado* o *no está iniciado* | Instálelo o ábralo, y ejecute `instalar.ps1` de nuevo |
| *Ya existen datos de Negocio+ en este equipo pero falta el archivo .env original* | Recupere el `.env` de su copia. Si no existe y tiene un respaldo reciente, pida ayuda antes de borrar nada |
| El puerto 5440 está en uso | Cambie `PUERTO` en `.env` y ejecute `instalar.ps1` |
| *No se pudo iniciar el servidor* | Ejecute `docker compose logs` en `infraestructura\local` y lea el último error |

## Acceso

| Mensaje | Qué hacer |
|---|---|
| *Usuario o contraseña incorrectos* | Revise mayúsculas. También aparece si el usuario está desactivado |
| *Demasiados intentos fallidos* | Espere 15 minutos o pida a un administrador que restablezca la contraseña |
| *Su sesión terminó* | Pasaron 16 horas o cambió su acceso. Inicie sesión de nuevo |
| *Su usuario no tiene permiso para esta operación* | Pida el permiso a un administrador |
| Nadie puede entrar como administrador | [Recuperar el acceso](07-respaldos-y-mantenimiento.md#recuperar-el-acceso-de-administrador) |

## Uso diario

| Mensaje o síntoma | Explicación |
|---|---|
| *Stock insuficiente* | Alguien vendió ese producto antes. Ajuste la cantidad o revise las existencias |
| *Ya existe un registro con esos datos* | El código de barras, la cédula, el usuario o la categoría ya está en uso |
| *No se puede eliminar: tiene registros relacionados* | Por ejemplo, un proveedor con pedidos |
| *No se guardó el cambio: el registro ya no existe, está cerrado o no tiene permiso* | Otra persona lo cambió. Vuelva a abrir el módulo |
| *Ya existe una planilla que cubre esas fechas* | Búsquela en la lista. Si es un borrador, puede eliminarlo |
| *Las deducciones de … superan su salario del período* | Reduzca *Otras deducciones* |
| La tarjeta *Último respaldo* está amarilla | Ejecute `herramientas.ps1 estado` y luego `respaldar` |
| La cámara no aparece | Permita el acceso en *Configuración de Windows → Privacidad → Cámara*, o use un lector USB |
| El CSV se ve en una sola columna | Ábralo desde Excel con *Datos → Desde texto/CSV* |

## Pedir soporte

Envíe el mensaje exacto, qué estaba haciendo y el archivo `%APPDATA%\NegocioPlus\errores.log`, si existe. Ahí solo se guardan los errores inesperados.

**No envíe** `.env`, archivos de conexión ni contraseñas.

## Límites conocidos

| Tema | Situación actual |
|---|---|
| Anular facturas y devoluciones | No existe. Una factura emitida no se modifica |
| Abonos a créditos | Solo pago completo |
| Pedidos recibidos en parte | Se recibe todo; las diferencias se corrigen en el inventario |
| Caja y bancos | No hay arqueo de caja ni conciliación bancaria |
| Compras de mercadería | No aparecen en el flujo de caja |
| Planilla | No calcula liquidaciones ni paga vacaciones o aguinaldo: solo los provisiona |
| Facturación fiscal | El PDF no está conectado con la DGI. Consulte con su contador los requisitos que aplican a su negocio |
| Cantidades | Números enteros; no se venden fracciones |
| Moneda | Solo córdobas |
| Listas largas | Facturas y proformas muestran hasta 1,000 filas; use los filtros de fecha en facturas |
| Sin conexión | La versión en la nube no funciona sin internet |
| Plataforma | Solo Windows |

## Glosario

| Término | Significado |
|---|---|
| Contenedor | Programa aislado que ejecuta Docker |
| Devengado | Total ganado antes de deducciones |
| IR | Impuesto sobre la Renta |
| INSS | Instituto Nicaragüense de Seguridad Social |
| INATEC | Aporte patronal para capacitación técnica |
| Migración | Archivo que actualiza la estructura de la base de datos |
| Proforma | Cotización; no es un comprobante de pago |
| Provisión | Monto que conviene apartar para un pago futuro |
| RBAC | Control de acceso basado en roles |
| TLS | Cifrado de la conexión entre la aplicación y el servidor |
