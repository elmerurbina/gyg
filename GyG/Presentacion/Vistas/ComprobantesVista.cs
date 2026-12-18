using GyG.Datos;
using GyG.Negocio;

namespace GyG.Presentacion.Vistas;

public sealed class FacturasVista : Vista
{
    private readonly Grilla _g = new(("id", "N°", 8, "0"), ("fecha", "Fecha", 16, "dd/MM/yyyy HH:mm"), ("cliente", "Cliente", 26, ""), ("telefono", "Teléfono", 13, ""),
        ("estado_pago", "Tipo", 10, ""), ("pagado", "Pagada", 8, ""), ("total", "Total", 14, "C2"), ("vendedor", "Vendedor", 13, ""));
    private readonly DateTimePicker _desde, _hasta;
    private readonly TextBox _buscar = Ui.Texto(pista: "Número, cliente o teléfono", ancho: 190);
    private readonly CheckBox _creditos = Ui.Casilla("Solo créditos pendientes (todas las fechas)", false);

    public FacturasVista()
    {
        (_desde, _hasta) = Rango(Recargar);
        _g.Resaltar = r => r.Cells["pagado"].Value is false ? Tema.AmarilloClaro : null;
        AlEscribir(_buscar, Recargar);
        _creditos.CheckedChanged += (_, _) => Recargar();
        var imprime = Sesion.Puede(Permisos.VentasVer, Permisos.VentasCrear);
        if (imprime) _g.AlDobleClic(Abrir);
        Ui.Apilar(this, Barra(Ui.Etiqueta("Desde"), _desde, Ui.Etiqueta("Hasta"), _hasta, _buscar, _creditos), Barra(
            Si(imprime, Ui.Boton("Ver / imprimir factura", Estilo.Primario, Abrir)),
            Si(Sesion.Puede(Permisos.VentasCreditos), Ui.Boton("Marcar crédito como pagado", Estilo.Guardar, Pagar)),
            Ui.Boton("Exportar", Estilo.Neutro, () => Ui.ExportarCsv(_g, "facturas"))), _g);
    }

    public override void Cargar() => _g.Enlazar(VentasDAO.Historial(_desde.Value, _hasta.Value, _buscar.Text.Trim(), _creditos.Checked));

    private void Abrir()
    {
        if (Seleccionado(_g) is { } id) Ui.Intentar(() => Documentos.Abrir($"factura_{id}", Documentos.Factura(id)));
    }

    private void Pagar()
    {
        if (Seleccionado(_g) is not { } id) return;
        if (_g.Valor("pagado") is true) { Ui.Info("Esa factura ya está pagada."); return; }
        if (Ui.Preguntar($"¿Registrar el pago de la factura N° {id} por {_g.Valor("total"):C2}?") && Ui.Intentar(() => VentasDAO.PagarCredito(id))) Recargar();
    }
}

public sealed class ProformasVista : Vista
{
    private readonly Grilla _g = new(("id", "N°", 10, "0"), ("fecha", "Fecha", 18, "dd/MM/yyyy HH:mm"), ("cliente", "Cliente", 32, ""), ("telefono", "Teléfono", 14, ""), ("total", "Total", 14, "C2"), ("estado", "Estado", 12, ""));

    public ProformasVista()
    {
        _g.Resaltar = r => r.Cells["estado"].Value is "Finalizada" ? Tema.VerdeClaro : null;
        _g.AlDobleClic(Abrir);
        Ui.Apilar(this, Barra(Ui.Boton("Ver / imprimir", Estilo.Primario, Abrir),
            Si(Sesion.Puede(Permisos.VentasCrear), Ui.Boton("Convertir en venta de contado", Estilo.Guardar, () => Completar("contado"))),
            Si(Sesion.Puede(Permisos.VentasCrear), Ui.Boton("Convertir en venta a crédito", Estilo.Primario, () => Completar("credito"))),
            Ui.Boton("Exportar", Estilo.Neutro, () => Ui.ExportarCsv(_g, "proformas"))),
            Ui.Etiqueta("Para crear una proforma, arme el carrito en Ventas y elija \"Guardar proforma\".", 9f, color: Tema.TextoSuave), _g);
    }

    public override void Cargar() => _g.Enlazar(ProformasDAO.Listar());

    private void Abrir()
    {
        if (Seleccionado(_g) is { } id) Ui.Intentar(() => Documentos.Abrir($"proforma_{id}", Documentos.Proforma(id)));
    }

    private void Completar(string estado)
    {
        if (Seleccionado(_g) is not { } id) return;
        if (_g.Valor("estado") is "Finalizada") { Ui.Info("Esa proforma ya se convirtió en venta."); return; }
        if (!Ui.Preguntar($"¿Convertir la proforma N° {id} en venta {(estado == "contado" ? "de contado" : "a crédito")}?")) return;
        var f = 0;
        if (!Ui.Intentar(() => f = ProformasDAO.Completar(id, estado))) return;
        Recargar();
        if (Ui.Preguntar($"Factura N° {f} registrada.\n¿Desea abrirla para imprimirla?")) Ui.Intentar(() => Documentos.Abrir($"factura_{f}", Documentos.Factura(f)));
    }
}
