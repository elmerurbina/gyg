# 10. Guía de módulos

[← Índice](README.md)

Las imágenes muestran datos de demostración. Si no ve un módulo o un botón, su rol no tiene ese permiso.

**Contenido:** [Inicio](#inicio) · [Ventas](#ventas) · [Facturas](#facturas) · [Proformas](#proformas) · [Inventario](#inventario) · [Pedidos](#pedidos) · [Clientes](#clientes) · [Costos](#costos) · [Empleados](#empleados) · [Planilla](#planilla) · [Contabilidad](#contabilidad) · [Gráficos](#gráficos) · [Usuarios y roles](#usuarios-y-roles) · [Auditoría](#auditoría) · [Mi negocio](#mi-negocio)

## Lo que es igual en todas las pantallas

- **Doble clic** en una fila la abre o la edita.
- Las filas **amarillas** requieren atención: poco stock, crédito pendiente, costo sin pagar, planilla en borrador.
- **Exportar** guarda lo que se ve en un archivo CSV para Excel.
- Los filtros *Desde* y *Hasta* empiezan en el mes actual.
- **Contraseña** y **Cerrar sesión** están arriba a la derecha.
- Los PDF se abren con el visor del equipo. Para conservarlos, guárdelos con otro nombre.

## Inicio

![Inicio](imagenes/01-inicio.png)

Muestra las ventas de hoy y del mes, lo que falta cobrar, el último respaldo, los productos por agotarse y los que vencen en 30 días. Cada persona ve solo las partes que su rol permite.

## Ventas

![Ventas](imagenes/02-ventas.png)

### Cobrar

1. Escriba el nombre o el código y presione Enter. Con un lector USB, solo escanee.
   - Si hay una sola coincidencia, se agrega al carrito.
   - Si hay varias, elija una y pulse **Agregar** o haga doble clic.
2. Ajuste el carrito con **Cambiar cantidad**, **Quitar** o **Vaciar**.
3. Elija o escriba el cliente. Si lo deja vacío, se usa *Consumidor final*.
4. Pulse:
   - **Cobrar de contado**, si paga ahora;
   - **Vender a crédito**, que exige nombre y teléfono;
   - **Guardar proforma**, para solo cotizar.
5. Confirme y, si quiere, abra el documento para imprimirlo.

El precio y el descuento no se cambian al vender: se editan en el inventario. Un cliente nuevo queda guardado automáticamente.

## Facturas

![Facturas](imagenes/03-facturas.png)

### Reimprimir

Busque por número exacto, cliente o teléfono, seleccione la factura y pulse **Ver / imprimir factura**.

### Cobrar un crédito

1. Marque **Solo créditos pendientes** para ver todos, sin importar la fecha.
2. Seleccione la factura y pulse **Marcar crédito como pagado**.

Se registra el pago **completo** con la fecha de hoy. El sistema no maneja abonos parciales.

## Proformas

![Proformas](imagenes/04-proformas.png)

Una proforma se crea en **Ventas → Guardar proforma**. No reserva existencias.

Para venderla, selecciónela y pulse **Convertir en venta de contado** o **a crédito**. Se respetan los precios cotizados, pero debe haber existencias suficientes. Cada proforma se convierte una sola vez.

## Inventario

![Inventario](imagenes/05-inventario.png)

### Agregar un producto

1. Pulse **Nuevo producto**.
2. Complete los datos. El *Precio final* se calcula mientras escribe.
3. Pulse **Guardar**.

### Usar el código de barras

Pulse **Leer código** y use la cámara, un lector USB o el teclado. Si el producto ya existe, se abre para editarlo. Si es nuevo, la aplicación busca un nombre sugerido en internet.

### Corregir existencias

Edite el producto y escriba la cantidad contada. El cambio queda en la auditoría con su nombre.

### Eliminar

El producto deja de aparecer, pero las facturas anteriores no cambian. Su código de barras queda libre para otro producto.

## Pedidos

![Pedidos](imagenes/06-pedidos.png)

1. En **Proveedores**, registre a quien le compra.
2. Pulse **Nuevo pedido** y elija el proveedor.
3. Se listan los productos con poco stock y una cantidad sugerida. Ajuste la columna verde **Pedir**; con 0 no se incluye. Para ver más productos, suba el límite de stock.
4. Pulse **Crear pedido** e imprima la orden.
5. Cuando llegue la mercadería, pulse **Marcar como recibido**: las unidades se suman al inventario.

Los productos que ya están en un pedido pendiente no se vuelven a sugerir. Al recibir se suma todo lo pedido; si llegó menos, corrija las existencias en **Inventario**. Recibir un pedido no cambia el costo del producto ni registra un pago.

## Clientes

![Clientes](imagenes/07-clientes.png)

Muestra cuánto ha comprado cada cliente, sus créditos pendientes y desde cuándo debe. Use **Nuevo cliente** y **Editar** para mantener sus datos.

El mismo nombre con otro teléfono se guarda como otro cliente. Para no duplicar, elíjalo de la lista al vender.

## Costos

![Costos](imagenes/08-costos.png)

### Registrar

1. Pulse **Registrar costo**.
2. Elija la categoría y escriba descripción, monto, método de pago y comprobante.
3. Desmarque **Ya está pagado** si aún lo debe.
4. Marque **Se repite cada mes** si es fijo.

### Costos mensuales

**Generar mensuales** copia al mes actual los costos que se repiten. Quedan pendientes de pago: cuando pague cada uno, edítelo y marque **Ya está pagado**. Pulsarlo dos veces no los duplica.

La tarjeta *Costo total* suma gastos, planilla aprobada y costo de lo vendido. Los costos creados por una planilla no se pueden modificar.

> No registre aquí la compra de mercadería. [Por qué](08-reglas-de-calculo.md#contabilidad).

## Empleados

![Empleados](imagenes/09-empleados.png)

- **Nuevo empleado**: el salario es mensual aunque pague por quincena.
- **Dar de baja**: indique el último día de trabajo. Se le pagan los días trabajados del período y deja de aparecer en los siguientes.
- **Mostrar inactivos** y **Reactivar**: para quien regresa.

Si cambia un salario, las planillas ya generadas no cambian. Elimine el borrador y genérelo de nuevo.

## Planilla

![Planilla](imagenes/10-planilla.png)

```mermaid
flowchart LR
    G["Generar"] --> B["Borrador"]
    B --> A["Ajustar días,<br/>horas extra y bonos"] --> B
    B -->|"Eliminar borrador"| X["Se descarta"]
    B -->|"Aprobar"| P["Aprobada<br/>no se modifica"]
    P --> C["Costo registrado"]
    P --> I["PDF y colillas"]
```

1. Pulse **Generar planilla** y elija una fecha del período.
2. Seleccione a cada persona con cambios y pulse **Ajustar días, horas extra y bonos**. El neto se recalcula al instante.
3. Revise **Planilla PDF**.
4. Pulse **Aprobar**. Se registra el costo y **ya no se puede modificar**.
5. Imprima las **Colillas de pago**, una página por empleado.

Con la opción automática activada, el borrador se crea cuando entra alguien con permiso para gestionar planillas. Siempre hace falta que una persona lo apruebe.

El sistema calcula, pero no transfiere dinero ni presenta declaraciones al INSS o a la DGI. Vea las [fórmulas](08-reglas-de-calculo.md#planilla-nicaragua).

## Contabilidad

![Contabilidad](imagenes/11-contabilidad.png)

| Pestaña | Responde a |
|---|---|
| Estado de resultados | ¿Gané o perdí? |
| Balance a hoy | ¿Cuánto tengo en inventario, me deben y debo? |
| Libro diario | ¿Qué movimientos hubo? |
| Ventas por producto | ¿Qué producto deja más utilidad? |
| Flujo de caja | ¿Cuánto se cobró y se pagó cada día? |

Un negocio puede tener utilidad y poco efectivo si vende mucho a crédito: compare el estado de resultados con el flujo de caja. Vea [cómo se calcula cada dato](08-reglas-de-calculo.md#contabilidad).

## Gráficos

![Gráficos](imagenes/12-graficos.png)

Ventas de los últimos 12 meses, mejores clientes, días con más ventas y productos menos vendidos. Las fechas se aplican a todos menos al primero.

## Usuarios y roles

![Usuarios](imagenes/13-usuarios.png)

| Necesita | Haga esto |
|---|---|
| Dar acceso a alguien | **Nuevo usuario** con contraseña temporal |
| Alguien olvidó su contraseña o está bloqueado | **Editar / restablecer contraseña** y escriba una nueva |
| Alguien dejó el trabajo | Edite y desmarque **Puede iniciar sesión** |
| Un rol distinto | Pestaña *Roles y permisos* → **Nuevo rol** |

Los usuarios no se borran, para que la auditoría conserve su historia.

![Roles y permisos](imagenes/13-roles-y-permisos.png)

Los cambios de permisos protegen los datos de inmediato. La persona debe volver a iniciar sesión para ver el menú actualizado.

## Auditoría

![Auditoría](imagenes/14-auditoria.png)

Filtre por fecha, usuario, acción o módulo y seleccione una fila. Abajo verá cada campo con su valor **antes** y **después**. Muestra hasta 2,000 registros; use fechas más cortas si necesita más.

## Mi negocio

![Mi negocio](imagenes/15-mi-negocio.png)

| Sección | Contenido |
|---|---|
| Identidad | Nombre, eslogan, propietario, RUC, contacto, dirección y logo |
| Facturas y documentos | Título, serie, mensaje al pie y cuándo avisar por poco stock |
| Planilla | Frecuencia, generación automática, INSS, INATEC y tabla del IR |

Pulse **Guardar cambios** al terminar. El logo acepta imágenes de hasta 15 MB y se ajusta solo. En otros equipos, el cambio se ve al volver a abrir la aplicación.
