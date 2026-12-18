using GyG.Datos;
using GyG.Negocio;

namespace GyG.Presentacion.Vistas;

public sealed class InicioVista : Vista
{
    private static bool VeInventario => Sesion.Puede(Permisos.InventarioVer, Permisos.InventarioEditar);
    private readonly Label _saludo = Ui.Etiqueta("", 11f, color: Tema.TextoSuave);
    private readonly FlowLayoutPanel _kpi = Ui.Fila();
    private readonly Grilla _stock = new(("nombre", "Producto", 70, ""), ("stock", "Existencias", 30, "N0"));
    private readonly Grilla _vencen = new(("nombre", "Producto", 55, ""), ("fecha_vencimiento", "Vence", 25, "dd/MM/yyyy"), ("stock", "Existencias", 20, "N0"));

    public InicioVista()
    {
        var dos = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, Visible = VeInventario };
        dos.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        dos.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        dos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        dos.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        dos.Controls.Add(Ui.Etiqueta("Productos por agotarse", 11f, FontStyle.Bold), 0, 0);
        dos.Controls.Add(Ui.Etiqueta("Vencidos o por vencer en 30 días", 11f, FontStyle.Bold), 1, 0);
        _stock.Margin = new Padding(0, 0, Ui.Px(14), 0);
        _vencen.Margin = Padding.Empty;
        dos.Controls.Add(_stock, 0, 1);
        dos.Controls.Add(_vencen, 1, 1);
        Ui.Apilar(this, _saludo, _kpi, dos);
    }

    public override void Cargar()
    {
        _saludo.Text = $"Hola, {Sesion.Nombre}. Hoy es {DateTime.Today:dddd d 'de' MMMM 'de' yyyy}.";
        var t = new List<Panel>();
        if (Sesion.Puede(Permisos.VentasVer, Permisos.Contabilidad))
        {
            var r = ReportesDAO.Inicio();
            t.Add(Ui.Tarjeta("Ventas de hoy", $"{r.VentasHoy:C2}", Tema.Verde, $"{r.FacturasHoy} factura(s)"));
            t.Add(Ui.Tarjeta("Ventas del mes", $"{r.VentasMes:C2}", Tema.Azul));
            t.Add(Ui.Tarjeta("Por cobrar", $"{r.PorCobrar:C2}", Tema.Amarillo, $"{r.CreditosActivos} crédito(s) pendiente(s)"));
        }
        if (Sesion.Puede(Permisos.Configuracion, Permisos.Usuarios))
        {
            var u = NegocioDAO.UltimoRespaldo();
            var viejo = u is null || DateTime.Now - u > TimeSpan.FromHours(48);
            t.Add(Ui.Tarjeta("Último respaldo", u is null ? "Ninguno" : $"{u:dd/MM HH:mm}", viejo ? Tema.Amarillo : Tema.Verde,
                viejo ? "Revise el servidor de respaldos" : "Respaldos automáticos al día"));
        }
        Ui.Tarjetas(_kpi, [.. t]);
        if (!VeInventario) return;
        _stock.Enlazar(ReportesDAO.BajoStock(Marca.Datos.UmbralStock));
        _vencen.Enlazar(ReportesDAO.PorVencer());
    }
}
