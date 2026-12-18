using System.Data;
using GyG.Datos;
using GyG.Entidades;
using GyG.Negocio;
using GyG.Utils;

namespace GyG.Presentacion.Vistas;

public sealed class PedidosVista : Vista
{
    private static bool Gestiona => Sesion.Puede(Permisos.PedidosGestionar);
    private readonly Grilla _g = new(("id", "N°", 8, "0"), ("fecha_solicitud", "Solicitado", 18, "dd/MM/yyyy HH:mm"), ("proveedor", "Proveedor", 28, ""), ("unidades", "Unidades", 10, "N0"),
        ("total_compra", "Costo estimado", 14, "C2"), ("estado", "Estado", 10, ""), ("fecha_recibido", "Recibido", 16, "dd/MM/yyyy HH:mm"));

    public PedidosVista()
    {
        _g.Resaltar = r => r.Cells["estado"].Value is "solicitado" ? Tema.AmarilloClaro : null;
        _g.AlDobleClic(Abrir);
        Ui.Apilar(this, Barra(
            Si(Gestiona, Ui.Boton("Nuevo pedido", Estilo.Guardar, () => { using var d = new NuevoPedidoForm(); if (d.ShowDialog(this) == DialogResult.OK) Recargar(); })),
            Si(Gestiona, Ui.Boton("Marcar como recibido", Estilo.Primario, Recibir)),
            Ui.Boton("Ver / imprimir", Estilo.Primario, Abrir),
            Ui.Boton("Proveedores", Estilo.Neutro, () => { using var d = new ProveedoresForm(); d.ShowDialog(this); Recargar(); }),
            Ui.Boton("Exportar", Estilo.Neutro, () => Ui.ExportarCsv(_g, "pedidos"))), _g);
    }

    public override void Cargar() => _g.Enlazar(PedidosDAO.Listar());

    private void Abrir()
    {
        if (Seleccionado(_g) is { } id) Ui.Intentar(() => Documentos.Abrir($"pedido_{id}", Documentos.Pedido(id)));
    }

    private void Recibir()
    {
        if (Seleccionado(_g) is not { } id) return;
        if (_g.Valor("estado") is "recibido") { Ui.Info("Ese pedido ya fue recibido."); return; }
        if (Ui.Preguntar($"¿Recibir el pedido N° {id}? Se sumarán {_g.Valor("unidades")} unidades al inventario.") && Ui.Intentar(() => PedidosDAO.Recibir(id))) Recargar();
    }
}

public sealed class NuevoPedidoForm : Form
{
    private readonly Grilla _g = new(("nombre", "Producto", 36, ""), ("descripcion", "Descripción", 26, ""), ("stock", "Stock", 10, "N0"), ("precio_inventario", "Costo", 14, "C2"), ("cantidad", "Pedir", 12, "0"));
    private readonly ComboBox _proveedor = Ui.Combo(Array.Empty<Proveedor>(), ancho: 220);
    private readonly NumericUpDown _umbral = Ui.Numero(Marca.Datos.UmbralStock, 0, 1_000_000, ancho: 90);

    public NuevoPedidoForm()
    {
        Ui.Preparar(this, "Nuevo pedido", 860, 540);
        _g.ReadOnly = false;
        foreach (DataGridViewColumn c in _g.Columns) c.ReadOnly = c.Name != "cantidad";
        _g.Columns["cantidad"]!.DefaultCellStyle.BackColor = Tema.VerdeClaro;
        _g.CellValidating += (_, e) =>
        {
            if (!_g.IsCurrentCellInEditMode || (int.TryParse($"{e.FormattedValue}", out var n) && n >= 0)) return;
            e.Cancel = true;
            Ui.Aviso("Escriba una cantidad entera, o 0 para no pedir el producto.");
        };
        _umbral.ValueChanged += (_, _) => Cargar();
        Ui.Apilar(this, Ui.Fila(Ui.Etiqueta("Proveedor"), _proveedor, Ui.Etiqueta("Productos con stock hasta"), _umbral, Ui.Boton("Crear pedido", Estilo.Guardar, Crear)),
            Ui.Etiqueta("Ajuste la columna verde \"Pedir\"; con 0 el producto no se incluye. Suba el límite de stock para ver más productos.", 9f, color: Tema.TextoSuave), _g);
        Load += (_, _) => Ui.Intentar(() =>
        {
            _proveedor.Items.AddRange([.. PedidosDAO.Proveedores()]);
            if (_proveedor.Items.Count > 0) _proveedor.SelectedIndex = 0;
            Cargar();
        });
    }

    private void Cargar() => Ui.Intentar(() => _g.DataSource = PedidosDAO.PorReabastecer((int)_umbral.Value));

    internal void Crear()
    {
        _g.EndEdit();
        if (_g.DataSource is not DataTable datos) return;
        if (_proveedor.SelectedItem is not Proveedor p) { Ui.Info("Registre primero un proveedor."); return; }
        BindingContext![datos].EndCurrentEdit();
        var lineas = datos.Rows.Cast<DataRow>().Where(r => r["cantidad"] is int n && n > 0)
            .Select(r => new PedidosDAO.LineaPedido((int)r["id"], (int)r["cantidad"], (decimal)r["precio_inventario"], (decimal)r["precio_venta"])).ToList();
        var id = 0;
        if (!Ui.Intentar(() => id = PedidosDAO.Crear(p.Id, lineas))) return;
        DialogResult = DialogResult.OK;
        if (Ui.Preguntar($"Pedido N° {id} creado.\n¿Desea abrir la orden para imprimirla?")) Ui.Intentar(() => Documentos.Abrir($"pedido_{id}", Documentos.Pedido(id)));
    }
}

public sealed class ProveedoresForm : Form
{
    private readonly Grilla _g = new(("nombre", "Proveedor", 40, ""), ("telefono", "Teléfono", 22, ""), ("direccion", "Dirección", 38, ""));

    public ProveedoresForm()
    {
        Ui.Preparar(this, "Proveedores", 640, 440);
        if (Sesion.Puede(Permisos.PedidosGestionar))
        {
            _g.AlDobleClic(() => Editar(false));
            Ui.Apilar(this, Ui.Fila(Ui.Boton("Agregar", Estilo.Guardar, () => Editar(true)), Ui.Boton("Editar", Estilo.Primario, () => Editar(false)), Ui.Boton("Eliminar", Estilo.Eliminar, () =>
            {
                if (_g.IdActual is { } id && Ui.Preguntar("¿Eliminar el proveedor?") && Ui.Intentar(() => PedidosDAO.EliminarProveedor(id))) Cargar();
            })), _g);
        }
        else Ui.Apilar(this, _g);
        Load += (_, _) => Cargar();
    }

    private void Cargar() => Ui.Intentar(() => _g.Enlazar(PedidosDAO.TablaProveedores()));

    private void Editar(bool nuevo)
    {
        var id = nuevo ? 0 : _g.IdActual;
        if (id is null) return;
        string V(string c) => nuevo ? "" : $"{_g.Valor(c)}";
        var d = new DialogoEdicion(nuevo ? "Nuevo proveedor" : "Editar proveedor");
        var n = d.Campo("Nombre *", Ui.Texto(V("nombre"), 150));
        var t = d.Campo("Teléfono", Ui.Texto(V("telefono"), 30));
        var u = d.Campo("Dirección", Ui.Texto(V("direccion"), 200));
        d.Guardar = () => PedidosDAO.GuardarProveedor(new Proveedor
        {
            Id = id.Value, Nombre = Formato.Nulo(n.Text) ?? throw new InvalidOperationException("Escriba el nombre."), Telefono = Formato.Nulo(t.Text), Direccion = Formato.Nulo(u.Text)
        });
        if (d.Mostrar(this)) Cargar();
    }
}
