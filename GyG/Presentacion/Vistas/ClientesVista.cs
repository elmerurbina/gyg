using System.Data;
using GyG.Datos;
using GyG.Entidades;
using GyG.Negocio;
using GyG.Utils;

namespace GyG.Presentacion.Vistas;

public sealed class ClientesVista : Vista
{
    private readonly Grilla _g = new(("nombre", "Cliente", 24, ""), ("telefono", "Teléfono", 12, ""), ("ubicacion", "Dirección", 20, ""), ("numero_compras", "Compras", 8, "N0"),
        ("total_compras", "Total comprado", 13, "C2"), ("creditos_activos", "Créditos", 8, "N0"), ("saldo", "Saldo pendiente", 13, "C2"), ("credito_mas_antiguo", "Desde", 10, "dd/MM/yyyy"));
    private readonly TextBox _buscar = Ui.Texto(pista: "Buscar cliente o teléfono");
    private DataTable? _datos;

    public ClientesVista()
    {
        var edita = Sesion.Puede(Permisos.ClientesEditar);
        _g.Resaltar = r => r.Cells["creditos_activos"].Value is long and > 0 ? Tema.AmarilloClaro : null;
        if (edita) _g.AlDobleClic(() => Editar(false));
        AlEscribir(_buscar, Filtrar);
        Ui.Apilar(this, Barra(_buscar, Si(edita, Ui.Boton("Nuevo cliente", Estilo.Guardar, () => Editar(true))), Si(edita, Ui.Boton("Editar", Estilo.Primario, () => Editar(false))),
            Ui.Boton("Exportar", Estilo.Neutro, () => Ui.ExportarCsv(_g, "clientes"))), _g);
    }

    public override void Cargar()
    {
        _datos = ClientesDAO.Resumen();
        Filtrar();
        _g.Enlazar(_datos);
    }

    private void Filtrar()
    {
        if (_datos is null) return;
        var q = string.Concat(_buscar.Text.Trim().Select(c => c switch { '\'' => "''", '[' or ']' or '*' or '%' => $"[{c}]", _ => c.ToString() }));
        _datos.DefaultView.RowFilter = q == "" ? "" : $"nombre LIKE '%{q}%' OR telefono LIKE '%{q}%'";
    }

    private void Editar(bool nuevo)
    {
        var id = nuevo ? 0 : Seleccionado(_g);
        if (id is null) return;
        string V(string c) => nuevo ? "" : $"{_g.Valor(c)}";
        var d = new DialogoEdicion(nuevo ? "Nuevo cliente" : "Editar cliente");
        var n = d.Campo("Nombre *", Ui.Texto(V("nombre"), 150));
        var t = d.Campo("Teléfono", Ui.Texto(V("telefono"), 30));
        var u = d.Campo("Dirección", Ui.Texto(V("ubicacion"), 200));
        d.Guardar = () => ClientesDAO.Guardar(new Cliente
        {
            Id = id.Value, Nombre = Formato.Nulo(n.Text) ?? throw new InvalidOperationException("Escriba el nombre."), Telefono = Formato.Nulo(t.Text), Ubicacion = Formato.Nulo(u.Text)
        });
        if (d.Mostrar(this)) Recargar();
    }
}
