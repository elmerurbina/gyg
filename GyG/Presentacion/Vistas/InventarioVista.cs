using GyG.Datos;
using GyG.Entidades;
using GyG.Negocio;
using GyG.Utils;

namespace GyG.Presentacion.Vistas;

public sealed class InventarioVista : Vista
{
    private static bool Edita => Sesion.Puede(Permisos.InventarioEditar);
    private readonly Grilla _g = new(("Codigo", "Código", 11, ""), ("Nombre", "Producto", 22, ""), ("Descripcion", "Descripción", 20, ""), ("Categoria", "Categoría", 12, ""),
        ("Stock", "Stock", 7, "N0"), ("PrecioInventario", "Costo", 10, "C2"), ("PrecioVenta", "Precio", 10, "C2"), ("Descuento", "Desc. %", 7, "0.##"), ("Iva", "IVA %", 6, "0.##"),
        ("PrecioFinal", "Precio final", 11, "C2"), ("FechaVencimiento", "Vence", 10, "dd/MM/yyyy"));
    private readonly TextBox _buscar = Ui.Texto(pista: "Buscar por nombre, código o categoría");
    private readonly FlowLayoutPanel _kpi = Ui.Fila();
    private List<Producto> _todos = [];

    public InventarioVista()
    {
        _g.Resaltar = r => r.DataBoundItem is Producto p && p.Stock <= Marca.Datos.UmbralStock ? Tema.AmarilloClaro : null;
        if (Edita) _g.AlDobleClic(Editar);
        AlEscribir(_buscar, Filtrar);
        Ui.Apilar(this, _kpi, Barra(_buscar,
            Si(Edita, Ui.Boton("Nuevo producto", Estilo.Guardar, () => AbrirDialogo(new Producto { Iva = 15 }))),
            Si(Edita, Ui.Boton("Leer código", Estilo.Primario, Escanear)),
            Si(Edita, Ui.Boton("Editar", Estilo.Primario, Editar)),
            Si(Edita, Ui.Boton("Eliminar", Estilo.Eliminar, Eliminar)),
            Si(Edita, Ui.Boton("Categorías", Estilo.Neutro, () => { using var d = new CategoriasForm(); d.ShowDialog(this); Recargar(); })),
            Ui.Boton("Exportar", Estilo.Neutro, () => Ui.ExportarCsv(_g, "inventario"))), _g);
    }

    public override void Cargar()
    {
        _todos = InventarioDAO.Listar();
        Ui.Tarjetas(_kpi, Ui.Tarjeta("Productos", $"{_todos.Count:N0}", Tema.Azul),
            Ui.Tarjeta("Valor del inventario", $"{_todos.Sum(p => Math.Max(p.Stock, 0) * p.PrecioInventario):C2}", Tema.Verde, "A precio de costo"),
            Ui.Tarjeta("Por agotarse", $"{_todos.Count(p => p.Stock <= Marca.Datos.UmbralStock):N0}", Tema.Amarillo, $"{Marca.Datos.UmbralStock} unidades o menos"));
        Filtrar();
    }

    private void Filtrar()
    {
        var q = _buscar.Text.Trim();
        _g.Enlazar(_todos.Where(p => q == "" || new[] { p.Nombre, p.Codigo, p.Categoria }.Any(x => x?.Contains(q, StringComparison.CurrentCultureIgnoreCase) == true)).ToList());
    }

    private Producto? Actual()
    {
        if (_g.Actual<Producto>() is { } p) return p;
        Ui.Info("Seleccione primero un producto.");
        return null;
    }

    private void Editar()
    {
        if (Actual() is { } p) AbrirDialogo(p);
    }

    private void Eliminar()
    {
        if (Actual() is { } p && Ui.Preguntar($"¿Eliminar \"{p.Nombre}\" del inventario?\nLas facturas anteriores no cambian.") && Ui.Intentar(() => InventarioDAO.Eliminar(p.Id))) Recargar();
    }

    private async void Escanear()
    {
        using var lector = new LectorCodigoForm();
        if (lector.ShowDialog(this) != DialogResult.OK || lector.Codigo is not { } codigo) return;
        Producto? p = null;
        if (!Ui.Intentar(() => p = InventarioDAO.PorCodigo(codigo))) return;
        if (p is null)
        {
            UseWaitCursor = true;
            var (nombre, descripcion) = await CatalogoExterno.Buscar(codigo);
            if (IsDisposed) return;
            UseWaitCursor = false;
            p = new Producto { Codigo = codigo, Nombre = nombre ?? "", Descripcion = descripcion, Iva = 15 };
        }
        AbrirDialogo(p);
    }

    private void AbrirDialogo(Producto p)
    {
        DialogoEdicion? d = null;
        if (Ui.Intentar(() => d = Dialogo(p)) && d!.Mostrar(this)) Recargar();
    }

    internal static DialogoEdicion Dialogo(Producto p)
    {
        const string sinCategoria = "(sin categoría)";
        var d = new DialogoEdicion(p.Id == 0 ? "Nuevo producto" : "Editar producto");
        var codigo = d.Campo("Código de barras", Ui.Texto(p.Codigo, 60));
        var nombre = d.Campo("Nombre *", Ui.Texto(p.Nombre, 150));
        var desc = d.Campo("Descripción", Ui.Texto(p.Descripcion, 500, true));
        var cats = InventarioDAO.Categorias();
        if (p.Categoria is { } actual && !cats.Contains(actual)) cats.Insert(0, actual);
        cats.Insert(0, sinCategoria);
        var cat = d.Campo("Categoría", Ui.Combo(cats, x => x == (p.Categoria ?? sinCategoria)));
        var costo = d.Campo("Precio de costo", Ui.Numero(p.PrecioInventario));
        var venta = d.Campo("Precio de venta", Ui.Numero(p.PrecioVenta));
        var descu = d.Campo("Descuento %", Ui.Numero(p.Descuento, 2, 100));
        var iva = d.Campo("IVA %", Ui.Numero(p.Iva, 2, 100));
        var final = d.Campo("Precio final", Ui.Etiqueta("", 10f, FontStyle.Bold, Tema.Verde));
        void Calcular() => final.Text = $"{new ProductoCarrito { Cantidad = 1, PrecioUnitario = venta.Value, Descuento = descu.Value, IVA = iva.Value }.Subtotal:C2}";
        foreach (var n in new[] { venta, descu, iva }) n.ValueChanged += (_, _) => Calcular();
        Calcular();
        var stock = d.Campo("Existencias", Ui.Numero(p.Stock, 0, 10_000_000, Math.Min(0, p.Stock)));
        var vence = d.Campo("Fecha de vencimiento", Ui.Fecha(p.FechaVencimiento, true));
        d.Guardar = () =>
        {
            var nuevo = new Producto
            {
                Id = p.Id, Nombre = Formato.Nulo(nombre.Text) ?? throw new InvalidOperationException("Escriba el nombre del producto."), Codigo = Formato.Nulo(codigo.Text),
                Descripcion = Formato.Nulo(desc.Text), Categoria = cat.SelectedIndex <= 0 ? null : cat.Text, PrecioInventario = costo.Value, PrecioVenta = venta.Value,
                Descuento = descu.Value, Iva = iva.Value, Stock = (int)stock.Value, FechaVencimiento = vence.Checked ? vence.Value.Date : null
            };
            if (costo.Value > venta.Value && !Ui.Preguntar("El costo es mayor que el precio de venta. ¿Guardar de todas formas?"))
                throw new InvalidOperationException("No se guardó. Corrija los precios.");
            InventarioDAO.Guardar(nuevo, nuevo.Stock - p.Stock);
        };
        return d;
    }
}

public sealed class CategoriasForm : Form
{
    private readonly Grilla _g = new(("nombre", "Categoría", 100, ""));

    public CategoriasForm()
    {
        Ui.Preparar(this, "Categorías", 420, 440);
        Ui.Apilar(this, Ui.Fila(
            Ui.Boton("Agregar", Estilo.Guardar, () => { if (DialogoEdicion.Pedir(this, "Nueva categoría", "Nombre") is { } n && Ui.Intentar(() => InventarioDAO.CrearCategoria(n))) Cargar(); }),
            Ui.Boton("Renombrar", Estilo.Primario, () =>
            {
                if (_g.IdActual is { } id && DialogoEdicion.Pedir(this, "Renombrar categoría", "Nombre", (string)_g.Valor("nombre")!) is { } n && Ui.Intentar(() => InventarioDAO.RenombrarCategoria(id, n))) Cargar();
            }),
            Ui.Boton("Eliminar", Estilo.Eliminar, () =>
            {
                if (_g.IdActual is { } id && Ui.Preguntar("¿Eliminar la categoría? Los productos conservan su texto.") && Ui.Intentar(() => InventarioDAO.EliminarCategoria(id))) Cargar();
            })), _g);
        Load += (_, _) => Cargar();
    }

    private void Cargar() => Ui.Intentar(() => _g.Enlazar(InventarioDAO.TablaCategorias()));
}
