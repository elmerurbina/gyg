using System.ComponentModel;
using GyG.Datos;
using GyG.Entidades;
using GyG.Negocio;

namespace GyG.Presentacion.Vistas;

/// <summary>Punto de venta: contado, crédito o proforma.</summary>
public sealed class VentasVista : Vista
{
    private readonly TextBox _buscar = Ui.Texto(pista: "Código de barras o nombre, y Enter", ancho: 250);
    private readonly Grilla _productos = new(("Nombre", "Producto", 44, ""), ("Stock", "Stock", 18, "N0"), ("PrecioFinal", "Precio final", 30, "C2"));
    private readonly Grilla _carrito = new(("Nombre", "Producto", 34, ""), ("Cantidad", "Cant.", 12, "N0"), ("PrecioUnitario", "Precio", 19, "C2"), ("Descuento", "Desc. %", 14, "0.##"), ("IVA", "IVA %", 12, "0.##"), ("Subtotal", "Total", 21, "C2"));
    private readonly BindingList<ProductoCarrito> _lineas = [];
    private readonly ComboBox _cliente = Ui.Combo(Array.Empty<Cliente>(), editable: true, ancho: 200);
    private readonly TextBox _telefono = Ui.Texto(maximo: 30, pista: "Teléfono", ancho: 110), _ubicacion = Ui.Texto(maximo: 200, pista: "Dirección", ancho: 180);
    private readonly Label _detalle = new() { Height = Ui.Px(70), TextAlign = ContentAlignment.MiddleRight, Font = Tema.Fuente(10f), BackColor = Color.White, Padding = new Padding(0, 0, Ui.Px(12), 0) };
    private readonly Label _total = new() { Height = Ui.Px(46), TextAlign = ContentAlignment.MiddleRight, Font = Tema.Fuente(18f, FontStyle.Bold), ForeColor = Color.White, BackColor = Tema.Verde, Padding = new Padding(0, 0, Ui.Px(12), 0) };
    private List<Producto> _todos = [];

    public VentasVista()
    {
        _carrito.DataSource = _lineas;
        _carrito.AlDobleClic(CambiarCantidad);
        _productos.AlDobleClic(AgregarSeleccion);
        AlEscribir(_buscar, Filtrar);
        _buscar.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            Buscar();
        };
        _cliente.DisplayMember = nameof(Cliente.Nombre);
        _cliente.SelectedIndexChanged += (_, _) =>
        {
            if (_cliente.SelectedItem is Cliente c) (_telefono.Text, _ubicacion.Text) = (c.Telefono ?? "", c.Ubicacion ?? "");
        };

        var izquierda = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, Ui.Px(14), 0) };
        Ui.Apilar(izquierda, Ui.Fila(_buscar, Ui.Boton("Agregar", Estilo.Primario, AgregarSeleccion)), _productos);

        var botones = Barra(
            Si(Sesion.Puede(Permisos.VentasCrear), Ui.Boton("Cobrar de contado", Estilo.Guardar, () => Vender("contado"))),
            Si(Sesion.Puede(Permisos.VentasCrear), Ui.Boton("Vender a crédito", Estilo.Primario, () => Vender("credito"))),
            Si(Sesion.Puede(Permisos.Proformas), Ui.Boton("Guardar proforma", Estilo.Neutro, GuardarProforma)));
        botones.Padding = new Padding(0, Ui.Px(10), 0, 0);
        var pie = new Panel { Height = Ui.Px(70 + 46 + 54) };
        Ui.Apilar(pie, _detalle, _total, botones);
        var derecha = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        Ui.Apilar(derecha, Ui.Fila(Ui.Etiqueta("Cliente"), _cliente, _telefono, _ubicacion),
            Ui.Fila(Ui.Boton("Cambiar cantidad", Estilo.Neutro, CambiarCantidad), Ui.Boton("Quitar", Estilo.Eliminar, Quitar), Ui.Boton("Vaciar", Estilo.Neutro, () => { _lineas.Clear(); Totales(); })), _carrito);
        pie.Dock = DockStyle.Bottom;
        derecha.Controls.Add(pie);

        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        t.Controls.Add(izquierda, 0, 0);
        t.Controls.Add(derecha, 1, 0);
        Controls.Add(t);
        Totales();
    }

    public override void Cargar()
    {
        _todos = InventarioDAO.Listar();
        _cliente.Items.Clear();
        _cliente.Items.AddRange([.. ClientesDAO.Listar()]);
        Filtrar();
    }

    private List<Producto> Coincidencias(string q) =>
        _todos.Where(p => q == "" || p.Nombre.Contains(q, StringComparison.CurrentCultureIgnoreCase) || p.Codigo?.StartsWith(q, StringComparison.OrdinalIgnoreCase) == true).ToList();

    private void Filtrar() => _productos.Enlazar(Coincidencias(_buscar.Text.Trim()));

    private void Buscar()
    {
        var q = _buscar.Text.Trim();
        if (q == "") return;
        var lista = Coincidencias(q);
        var p = _todos.FirstOrDefault(x => string.Equals(x.Codigo, q, StringComparison.OrdinalIgnoreCase)) ?? (lista.Count == 1 ? lista[0] : null);
        if (p is not null)
        {
            Agregar(p);
            _buscar.Clear();
        }
        else if (lista.Count == 0) Ui.Info("No se encontró ningún producto con ese código o nombre.");
    }

    private void AgregarSeleccion()
    {
        if (_productos.Actual<Producto>() is { } p) Agregar(p);
        _buscar.Focus();
    }

    internal void Agregar(Producto p)
    {
        var l = _lineas.FirstOrDefault(x => x.Id == p.Id);
        if ((l?.Cantidad ?? 0) + 1 > p.Stock) { Ui.Aviso($"No hay más existencias de \"{p.Nombre}\" (stock: {p.Stock})."); return; }
        if (l is null) _lineas.Add(new ProductoCarrito { Id = p.Id, Nombre = p.Nombre, Stock = p.Stock, Cantidad = 1, PrecioUnitario = p.PrecioVenta, IVA = p.Iva, Descuento = p.Descuento });
        else l.Cantidad++;
        Totales();
    }

    private void CambiarCantidad()
    {
        if (_carrito.Actual<ProductoCarrito>() is not { } l) return;
        var d = new DialogoEdicion(l.Nombre, "Aceptar", 380);
        var n = d.Campo("Cantidad", Ui.Numero(l.Cantidad, 0, Math.Max(l.Stock, 1), 1));
        d.Nota($"Existencias disponibles: {l.Stock}");
        d.Guardar = () => l.Cantidad = (int)n.Value;
        if (d.Mostrar(this)) Totales();
    }

    private void Quitar()
    {
        if (_carrito.Actual<ProductoCarrito>() is { } l) _lineas.Remove(l);
        Totales();
    }

    private void Totales()
    {
        _carrito.Refresh();
        _detalle.Text = $"Subtotal: {_lineas.Sum(l => l.Base):C2}\nDescuento: {_lineas.Sum(l => l.MontoDescuento):C2}\nIVA: {_lineas.Sum(l => l.MontoIva):C2}";
        _total.Text = $"TOTAL  {_lineas.Sum(l => l.Subtotal):C2}";
    }

    private IEnumerable<(int, int)> Detalles => _lineas.Select(l => (l.Id, l.Cantidad));

    internal int? Vender(string estado)
    {
        if (_lineas.Count == 0) { Ui.Info("Agregue productos al carrito."); return null; }
        if (!Ui.Preguntar($"¿Registrar la venta {(estado == "contado" ? "de contado" : "a crédito")} por {_lineas.Sum(l => l.Subtotal):C2}?")) return null;
        var id = 0;
        if (!Ui.Intentar(() => id = VentasDAO.Registrar(_cliente.Text, _telefono.Text, _ubicacion.Text, estado, Detalles))) return null;
        Terminar($"Factura N° {id} registrada.", $"factura_{id}", () => Documentos.Factura(id));
        return id;
    }

    private void GuardarProforma()
    {
        if (_lineas.Count == 0) { Ui.Info("Agregue productos al carrito."); return; }
        var id = 0;
        if (Ui.Intentar(() => id = ProformasDAO.Registrar(_cliente.Text, _telefono.Text, _ubicacion.Text, Detalles)))
            Terminar($"Proforma N° {id} guardada.", $"proforma_{id}", () => Documentos.Proforma(id));
    }

    private void Terminar(string mensaje, string archivo, Func<byte[]> pdf)
    {
        _lineas.Clear();
        _cliente.SelectedIndex = -1;
        _cliente.Text = _telefono.Text = _ubicacion.Text = "";
        Totales();
        Recargar();
        if (Ui.Preguntar(mensaje + "\n¿Desea abrir el documento para imprimirlo?")) Ui.Intentar(() => Documentos.Abrir(archivo, pdf()));
    }
}
