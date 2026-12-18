using GyG.Datos;
using GyG.Entidades;
using GyG.Negocio;
using GyG.Utils;

namespace GyG.Presentacion.Vistas;

/// <summary>Todos los costos del negocio: gastos registrados, planillas aprobadas y costo de la mercadería vendida.</summary>
public sealed class CostosVista : Vista
{
    private static readonly string[] Metodos = ["Efectivo", "Transferencia", "Tarjeta", "Cheque", "Crédito"];
    private readonly Grilla _g = new(("fecha", "Fecha", 10, "dd/MM/yyyy"), ("categoria", "Categoría", 15, ""), ("descripcion", "Descripción", 28, ""), ("proveedor", "Proveedor", 14, ""),
        ("metodo_pago", "Pago", 11, ""), ("comprobante", "Comprobante", 12, ""), ("monto", "Monto", 12, "C2"), ("pagado", "Pagado", 8, ""), ("recurrente", "Mensual", 8, ""));
    private readonly FlowLayoutPanel _kpi = Ui.Fila();
    private readonly DateTimePicker _desde, _hasta;
    private readonly ComboBox _categoria = Ui.Combo([new Opcion { Nombre = "Todas las categorías" }]);

    public CostosVista()
    {
        (_desde, _hasta) = Rango(Recargar);
        var g = Sesion.Puede(Permisos.CostosGestionar);
        _g.Resaltar = r => r.Cells["pagado"].Value is false ? Tema.AmarilloClaro : null;
        if (g) _g.AlDobleClic(Editar);
        _categoria.SelectedIndexChanged += (_, _) => Recargar();
        Ui.Apilar(this, _kpi, Barra(Ui.Etiqueta("Desde"), _desde, Ui.Etiqueta("Hasta"), _hasta, _categoria), Barra(
            Si(g, Ui.Boton("Registrar costo", Estilo.Guardar, () => AbrirDialogo(new Gasto()))), Si(g, Ui.Boton("Editar", Estilo.Primario, Editar)),
            Si(g, Ui.Boton("Eliminar", Estilo.Eliminar, Eliminar)), Si(g, Ui.Boton("Generar mensuales", Estilo.Primario, Recurrentes)),
            Si(g, Ui.Boton("Nueva categoría", Estilo.Neutro, NuevaCategoria)), Ui.Boton("Exportar", Estilo.Neutro, () => Ui.ExportarCsv(_g, "costos"))), _g);
    }

    public override void Cargar()
    {
        if (_categoria.Items.Count == 1) _categoria.Items.AddRange([.. CostosDAO.Categorias()]);
        var r = CostosDAO.Totales(_desde.Value, _hasta.Value);
        Ui.Tarjetas(_kpi, Ui.Tarjeta("Costo total", $"{r.Operativos + r.Planilla + r.CostoVentas:C2}", Tema.Azul, "Del período elegido"),
            Ui.Tarjeta("Gastos operativos", $"{r.Operativos:C2}", Tema.Verde), Ui.Tarjeta("Planilla aprobada", $"{r.Planilla:C2}", Tema.Verde),
            Ui.Tarjeta("Costo de lo vendido", $"{r.CostoVentas:C2}", Tema.Verde), Ui.Tarjeta("Pendiente de pago", $"{r.Pendiente:C2}", Tema.Amarillo));
        _g.Enlazar(CostosDAO.Listar(_desde.Value, _hasta.Value, (_categoria.SelectedItem as Opcion)?.Id));
    }

    private bool EsDePlanilla()
    {
        if (_g.Valor("de_planilla") is not true) return false;
        Ui.Info("Ese costo viene de una planilla aprobada y no se puede modificar.");
        return true;
    }

    private void Editar()
    {
        if (Seleccionado(_g) is not { } id || EsDePlanilla()) return;
        Gasto? x = null;
        if (Ui.Intentar(() => x = CostosDAO.Obtener(id))) AbrirDialogo(x!);
    }

    private void Eliminar()
    {
        if (Seleccionado(_g) is not { } id || EsDePlanilla()) return;
        if (Ui.Preguntar($"¿Eliminar \"{_g.Valor("descripcion")}\" por {_g.Valor("monto"):C2}?") && Ui.Intentar(() => CostosDAO.Eliminar(id))) Recargar();
    }

    private void Recurrentes()
    {
        if (!Ui.Preguntar($"¿Copiar a {DateTime.Today:MMMM yyyy} los costos marcados como mensuales?\nQuedarán como pendientes de pago.")) return;
        var n = 0;
        if (!Ui.Intentar(() => n = CostosDAO.GenerarRecurrentes(DateTime.Today))) return;
        Ui.Info(n == 0 ? "No había costos mensuales por generar." : $"Se generaron {n} costo(s).");
        Recargar();
    }

    private void NuevaCategoria()
    {
        if (DialogoEdicion.Pedir(this, "Nueva categoría de costo", "Nombre") is not { } n || !Ui.Intentar(() => CostosDAO.CrearCategoria(n))) return;
        while (_categoria.Items.Count > 1) _categoria.Items.RemoveAt(1);
        _categoria.SelectedIndex = 0;
        Recargar();
    }

    private void AbrirDialogo(Gasto x)
    {
        DialogoEdicion? d = null;
        if (Ui.Intentar(() => d = Dialogo(x)) && d!.Mostrar(this)) Recargar();
    }

    internal static DialogoEdicion Dialogo(Gasto x)
    {
        var d = new DialogoEdicion(x.Id == 0 ? "Registrar costo" : "Editar costo");
        var fecha = d.Campo("Fecha", Ui.Fecha(x.Fecha));
        var cat = d.Campo("Categoría *", Ui.Combo(CostosDAO.Categorias(), c => c.Id == x.IdCategoria));
        var desc = d.Campo("Descripción *", Ui.Texto(x.Descripcion, 300));
        var monto = d.Campo("Monto *", Ui.Numero(x.Monto));
        var provs = PedidosDAO.Proveedores().Select(p => new Opcion { Id = p.Id, Nombre = p.Nombre }).Prepend(new Opcion { Nombre = "(ninguno)" });
        var prov = d.Campo("Proveedor", Ui.Combo(provs, p => p.Id == x.IdProveedor));
        var metodo = d.Campo("Método de pago", Ui.Combo(Metodos.Append(x.MetodoPago).Distinct(), m => m == x.MetodoPago));
        var comp = d.Campo("N° de comprobante", Ui.Texto(x.Comprobante, 60));
        var pagado = d.Campo("", Ui.Casilla("Ya está pagado", x.Pagado));
        var rec = d.Campo("", Ui.Casilla("Se repite cada mes", x.Recurrente));
        d.Guardar = () => CostosDAO.Guardar(new Gasto
        {
            Id = x.Id, Fecha = fecha.Value, IdCategoria = (cat.SelectedItem as Opcion)?.Id ?? throw new InvalidOperationException("Elija una categoría."),
            Descripcion = Formato.Nulo(desc.Text) ?? throw new InvalidOperationException("Escriba una descripción."),
            Monto = monto.Value > 0 ? monto.Value : throw new InvalidOperationException("El monto debe ser mayor que 0."),
            IdProveedor = (prov.SelectedItem as Opcion)?.Id, MetodoPago = metodo.Text, Comprobante = Formato.Nulo(comp.Text), Pagado = pagado.Checked, Recurrente = rec.Checked
        });
        return d;
    }
}
