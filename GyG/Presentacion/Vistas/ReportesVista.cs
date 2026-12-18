using System.Data;
using GyG.Datos;

namespace GyG.Presentacion.Vistas;

public sealed class ContabilidadVista : Vista
{
    private readonly DateTimePicker _desde, _hasta;
    private readonly FlowLayoutPanel _kpi = Ui.Fila();
    private readonly TabControl _tabs = new() { Padding = new Point(Ui.Px(14), Ui.Px(5)) };
    private readonly Grilla _resultados = new(("concepto", "Concepto", 70, ""), ("monto", "Monto", 30, "C2"));
    private readonly Grilla _balance = new(("cuenta", "Cuenta", 70, ""), ("monto", "Monto", 30, "C2"));
    private readonly Grilla _diario = new(("fecha", "Fecha", 18, "dd/MM/yyyy HH:mm"), ("descripcion", "Descripción", 48, ""), ("ingreso", "Ingreso", 17, "C2"), ("egreso", "Egreso", 17, "C2"));
    private readonly Grilla _productos = new(("producto", "Producto", 40, ""), ("unidades", "Unidades", 12, "N0"), ("ventas", "Ventas sin IVA", 16, "C2"), ("costo", "Costo", 16, "C2"), ("utilidad", "Utilidad", 16, "C2"));
    private readonly Grilla _flujo = new(("dia", "Día", 25, "dd/MM/yyyy"), ("ingresos", "Cobrado", 25, "C2"), ("egresos", "Pagado", 25, "C2"), ("neto", "Neto", 25, "C2"));

    public ContabilidadVista()
    {
        (_desde, _hasta) = Rango(Recargar);
        foreach (var (t, g) in new[] { ("Estado de resultados", _resultados), ("Balance a hoy", _balance), ("Libro diario", _diario), ("Ventas por producto", _productos), ("Flujo de caja", _flujo) })
        {
            var p = new TabPage(t) { BackColor = Color.White };
            p.Controls.Add(g);
            _tabs.TabPages.Add(p);
        }
        _resultados.Resaltar = r => r.Cells["concepto"].Value is string s && s.StartsWith("UTILIDAD") ? Tema.AzulClaro : null;
        Ui.Apilar(this, Barra(Ui.Etiqueta("Desde"), _desde, Ui.Etiqueta("Hasta"), _hasta,
            Ui.Boton("Exportar pestaña", Estilo.Neutro, () => Ui.ExportarCsv((Grilla)_tabs.SelectedTab!.Controls[0], "reporte"))), _kpi, _tabs);
    }

    public override void Cargar()
    {
        var (d, h) = (_desde.Value, _hasta.Value);
        var r = ReportesDAO.EstadoResultados(d, h);
        Ui.Tarjetas(_kpi, Ui.Tarjeta("Ventas netas", $"{r.Ventas:C2}", Tema.Azul, $"IVA cobrado: {r.IvaCobrado:C2}"), Ui.Tarjeta("Utilidad bruta", $"{r.UtilidadBruta:C2}", Tema.Verde),
            Ui.Tarjeta("Gastos y planilla", $"{r.Gastos:C2}", Tema.Amarillo), Ui.Tarjeta("Utilidad neta estimada", $"{r.UtilidadNeta:C2}", r.UtilidadNeta >= 0 ? Tema.Verde : Tema.Amarillo));
        var t = new DataTable();
        t.Columns.Add("concepto", typeof(string));
        t.Columns.Add("monto", typeof(decimal));
        t.Rows.Add("Ventas netas (sin IVA, con descuentos aplicados)", r.Ventas);
        t.Rows.Add("(-) Costo de lo vendido", -r.CostoVentas);
        t.Rows.Add("UTILIDAD BRUTA", r.UtilidadBruta);
        foreach (DataRow f in ReportesDAO.GastosPorCategoria(d, h).Rows) t.Rows.Add($"(-) {f["categoria"]}", -(decimal)f["monto"]);
        t.Rows.Add("UTILIDAD ANTES DE IMPUESTO", r.AntesDeImpuesto);
        t.Rows.Add("(-) IR estimado (30 %)", -r.ImpuestoEstimado);
        t.Rows.Add("UTILIDAD NETA ESTIMADA", r.UtilidadNeta);
        _resultados.Enlazar(t);
        _balance.Enlazar(ReportesDAO.Balance());
        _diario.Enlazar(ReportesDAO.LibroDiario(d, h));
        _productos.Enlazar(ReportesDAO.VentasPorProducto(d, h));
        _flujo.Enlazar(ReportesDAO.FlujoCaja(d, h));
    }
}

public sealed class GraficosVista : Vista
{
    private readonly DateTimePicker _desde, _hasta;
    private readonly TableLayoutPanel _t = new() { ColumnCount = 2, RowCount = 2 };

    public GraficosVista()
    {
        (_desde, _hasta) = Rango(Recargar);
        for (var i = 0; i < 2; i++)
        {
            _t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            _t.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        }
        Ui.Apilar(this, Barra(Ui.Etiqueta("Desde"), _desde, Ui.Etiqueta("Hasta"), _hasta), _t);
    }

    public override void Cargar()
    {
        var (d, h) = (_desde.Value, _hasta.Value);
        Barras[] graficos =
        [
            new("Ventas de los últimos 12 meses (C$)", ReportesDAO.VentasPorMes(), Tema.Azul, true),
            new("Mejores clientes (C$)", ReportesDAO.MejoresClientes(d, h), Tema.Verde, false),
            new("Días con más ventas (C$)", ReportesDAO.DiasConMasVentas(d, h), Tema.Azul, false),
            new("Productos menos vendidos (unidades)", ReportesDAO.MenosVendidos(d, h), Tema.Amarillo, false),
        ];
        while (_t.Controls.Count > 0) _t.Controls[0].Dispose();
        for (var i = 0; i < 4; i++) _t.Controls.Add(graficos[i], i % 2, i / 2);
    }
}

/// <summary>Gráfico de barras sencillo: horizontales para comparar nombres, verticales para series de tiempo.</summary>
public sealed class Barras : Control
{
    private readonly string _titulo;
    private readonly (string Etiqueta, double Valor)[] _datos;
    private readonly Color _color;
    private readonly bool _verticales;

    public Barras(string titulo, DataTable datos, Color color, bool verticales)
    {
        (_titulo, _color, _verticales) = (titulo, color, verticales);
        _datos = [.. datos.Rows.Cast<DataRow>().Select(r => ($"{r["etiqueta"]}", Convert.ToDouble(r["valor"])))];
        DoubleBuffered = ResizeRedraw = true;
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Margin = new Padding(0, 0, Ui.Px(12), Ui.Px(12));
        AccessibleName = titulo + ": " + string.Join(", ", _datos.Select(d => $"{d.Etiqueta} {d.Valor:N0}"));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        using var negrita = Tema.Fuente(10.5f, FontStyle.Bold);
        using var fuente = Tema.Fuente(8.5f);
        using var pincel = new SolidBrush(_color);
        using var linea = new Pen(Tema.Borde);
        const TextFormatFlags base_ = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        int m = Ui.Px(14), arriba = Ui.Px(44), textoAlto = Ui.Px(20);
        TextRenderer.DrawText(g, _titulo, negrita, new Rectangle(m, Ui.Px(8), Width - 2 * m, Ui.Px(26)), Tema.Texto, base_);
        var area = new Rectangle(m, arriba, Width - 2 * m, Height - arriba - m);
        if (_datos.Length == 0 || area.Height < textoAlto)
        {
            TextRenderer.DrawText(g, "Sin datos en el período", fuente, area, Tema.TextoSuave, base_ | TextFormatFlags.HorizontalCenter);
            return;
        }
        var maximo = Math.Max(_datos.Max(d => d.Valor), 1);
        if (_verticales)
        {
            float paso = (float)area.Width / _datos.Length, alto = area.Height - 2 * textoAlto;
            for (var i = 0; i < _datos.Length; i++)
            {
                var h = (float)(_datos[i].Valor / maximo * alto);
                var x = area.X + i * paso;
                var piso = area.Bottom - textoAlto;
                g.FillRectangle(pincel, x + paso * 0.2f, piso - h, paso * 0.6f, h);
                if (_datos[i].Valor > 0)
                    TextRenderer.DrawText(g, Corto(_datos[i].Valor), fuente, new Rectangle((int)x, (int)(piso - h) - textoAlto, (int)paso, textoAlto), Tema.Texto, base_ | TextFormatFlags.HorizontalCenter);
                TextRenderer.DrawText(g, _datos[i].Etiqueta, fuente, new Rectangle((int)x, piso, (int)paso, textoAlto), Tema.TextoSuave, base_ | TextFormatFlags.HorizontalCenter);
            }
            g.DrawLine(linea, area.X, area.Bottom - textoAlto, area.Right, area.Bottom - textoAlto);
            return;
        }
        int etiqueta = (int)(area.Width * 0.32), valor = Ui.Px(84), ancho = area.Width - etiqueta - valor;
        var fila = Math.Min(area.Height / (float)_datos.Length, Ui.Px(40));
        for (var i = 0; i < _datos.Length; i++)
        {
            var y = (int)(area.Y + i * fila);
            var w = (float)(_datos[i].Valor / maximo * ancho);
            TextRenderer.DrawText(g, _datos[i].Etiqueta, fuente, new Rectangle(area.X, y, etiqueta - Ui.Px(8), (int)fila), Tema.Texto, base_ | TextFormatFlags.Right);
            g.FillRectangle(pincel, area.X + etiqueta, y + fila * 0.2f, Math.Max(w, 1), fila * 0.6f);
            TextRenderer.DrawText(g, $"{_datos[i].Valor:N0}", fuente, new Rectangle(area.X + etiqueta + (int)w + Ui.Px(4), y, valor, (int)fila), Tema.Texto, base_);
        }
    }

    private static string Corto(double v) => v >= 1e6 ? $"{v / 1e6:0.#}M" : v >= 1e4 ? $"{v / 1e3:0.#}k" : $"{v:N0}";
}
