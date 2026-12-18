# 8. Reglas de cálculo

[← Índice](README.md)

Todos los montos son córdobas (C$), redondeados a dos decimales. Los ejemplos salen de los datos de demostración.

## Ventas

Cada línea se calcula así:

```text
base      = precio de venta × cantidad
descuento = base × descuento %
IVA       = (base − descuento) × IVA %
total     = base − descuento + IVA
```

**Ejemplo.** Café a C$135.00, descuento 5 %, IVA 15 %, cantidad 1:

| Paso | Monto |
|---|---:|
| Base | 135.00 |
| Descuento 5 % | −6.75 |
| IVA 15 % sobre 128.25 | 19.24 |
| **Total** | **147.49** |

- El precio de venta se escribe **sin IVA**.
- El precio, el descuento y el IVA salen del inventario en el momento de cobrar.
- Una proforma conserva los precios cotizados aunque después cambie el inventario.

## Existencias

| Operación | Efecto |
|---|---|
| Venta o proforma convertida | Resta |
| Pedido recibido | Suma |
| Editar las existencias de un producto | Suma o resta la diferencia, sin borrar ventas hechas mientras la ventana estaba abierta |
| Proforma guardada, pedido solicitado | No cambia nada |

No se puede vender más de lo que hay.

## Planilla (Nicaragua)

> Los valores iniciales son parámetros editables en **Mi negocio**. Confírmelos con su contador antes del primer pago, porque la ley puede cambiar.

| Parámetro | Valor inicial |
|---|---|
| INSS laboral | 7 % |
| INSS patronal, menos de 50 empleados | 21.5 % |
| INSS patronal, 50 o más empleados | 22.5 % |
| INATEC | 2 % |
| Horas extra | El doble de la hora normal |

Tabla anual del IR:

| Renta anual desde | Impuesto base | % sobre el exceso |
|---:|---:|---:|
| 0 | 0 | 0 % |
| 100,000 | 0 | 15 % |
| 200,000 | 15,000 | 20 % |
| 350,000 | 45,000 | 25 % |
| 500,000 | 82,500 | 30 % |

### Fórmulas

```text
salario ordinario = salario mensual ÷ 30 × días
hora extra        = salario mensual ÷ 30 ÷ 8 × 2
devengado         = ordinario + horas extra + otros ingresos
INSS laboral      = devengado × 7 %
neto              = devengado − INSS laboral − IR − otras deducciones

INSS patronal     = devengado × 21.5 %  (o 22.5 %)
INATEC            = devengado × 2 %
costo del negocio = devengado + INSS patronal + INATEC
```

**IR.** El salario ordinario del período, ya sin INSS, se proyecta al año (× 24 quincenas o × 12 meses). Se aplica la tabla y se divide entre los mismos períodos. Las horas extra y otros ingresos no se proyectan: solo se suma el impuesto adicional que causan sobre la renta anual.

### Ejemplo: quincena con horas extra

Salario mensual C$9,200, 15 días, 6 horas extra, C$500 de bono y C$200 de préstamo:

| Concepto | Cálculo | Monto |
|---|---|---:|
| Ordinario | 9,200 ÷ 30 × 15 | 4,600.00 |
| Horas extra | 9,200 ÷ 30 ÷ 8 × 2 × 6 | 460.00 |
| Otros ingresos | | 500.00 |
| **Devengado** | | **5,560.00** |
| INSS laboral | 7 % | −389.20 |
| IR sobre el salario | (4,600 × 0.93 × 24 − 100,000) × 15 % ÷ 24 | −16.70 |
| IR sobre los extras | 960 × 0.93 × 15 % | −133.92 |
| Otras deducciones | | −200.00 |
| **Neto a recibir** | | **4,820.18** |
| INSS patronal | 21.5 % | 1,195.40 |
| INATEC | 2 % | 111.20 |
| **Costo para el negocio** | | **6,866.60** |

### Ejemplo: mes completo

Salario mensual C$20,000, planilla mensual:

| Concepto | Cálculo | Monto |
|---|---|---:|
| Devengado | | 20,000.00 |
| INSS laboral | 7 % | −1,400.00 |
| IR | (15,000 + (223,200 − 200,000) × 20 %) ÷ 12 | −1,636.67 |
| **Neto a recibir** | | **16,963.33** |

### Períodos y días

- Quincenal: del 1 al 15 y del 16 al último día. Mensual: todo el mes.
- Un período completo vale 15 o 30 días, sin importar cuántos tenga el mes.
- A quien entró o salió a mitad del período se le pagan los días calendario trabajados.
- La cantidad de empleados de la planilla decide qué INSS patronal se aplica.

### Provisiones

La planilla muestra vacaciones y aguinaldo (salario ordinario ÷ 12 cada uno) como **información**. No forman parte del costo registrado ni se pagan desde el sistema.

## Contabilidad

| Dato | Cómo se obtiene |
|---|---|
| Ventas netas | Ventas del período, con descuento y sin IVA, **estén cobradas o no** |
| Costo de lo vendido | Unidades × costo que tenía el producto al venderse |
| Utilidad bruta | Ventas netas − costo de lo vendido |
| Gastos y planilla | Todos los costos del período, pagados o pendientes |
| IR estimado | 30 % de la utilidad antes de impuesto, si es positiva |
| Utilidad neta estimada | Utilidad antes de impuesto − IR estimado |
| Flujo de caja | Solo lo cobrado y lo pagado, en su fecha |
| Patrimonio estimado | Inventario a costo + créditos por cobrar − costos pendientes. No incluye caja ni bancos |

> **No registre la compra de mercadería como costo.** Su costo ya se cuenta cuando se vende ("Costo de lo vendido"), y registrarla también en *Costos* la restaría dos veces. Como recibir un pedido tampoco registra un pago, el flujo de caja no incluye las compras de mercadería.

Estos reportes ayudan a administrar el negocio. No sustituyen la contabilidad formal ni las declaraciones de impuestos.
