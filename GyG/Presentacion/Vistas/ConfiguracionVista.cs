using System.Data;
using GyG.Datos;
using GyG.Entidades;
using GyG.Negocio;
using GyG.Utils;

namespace GyG.Presentacion.Vistas;

/// <summary>Personalización del negocio: al guardar se actualizan todas las vistas y los formatos impresos.</summary>
public sealed class ConfiguracionVista : Vista
{
    private readonly TableLayoutPanel _t = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 4, Dock = DockStyle.Top, BackColor = Color.White, Padding = new Padding(Ui.Px(18), Ui.Px(4), Ui.Px(18), Ui.Px(16)) };
    private readonly PictureBox _logo = new() { Size = new Size(Ui.Px(220), Ui.Px(110)), SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White };
    private readonly TextBox _nombre = Ui.Texto(maximo: 100), _eslogan = Ui.Texto(maximo: 120), _propietario = Ui.Texto(maximo: 100), _ruc = Ui.Texto(maximo: 30), _telefono = Ui.Texto(maximo: 60),
        _email = Ui.Texto(maximo: 120), _direccion = Ui.Texto(maximo: 250, multilinea: true), _titulo = Ui.Texto(maximo: 40), _serie = Ui.Texto(maximo: 10), _pie = Ui.Texto(maximo: 250, multilinea: true);
    private readonly NumericUpDown _umbral = Ui.Numero(10, 0, 1_000_000), _inss = Ui.Numero(0, 2, 100), _patMenor = Ui.Numero(0, 2, 100), _patMayor = Ui.Numero(0, 2, 100), _inatec = Ui.Numero(0, 2, 100);
    private readonly ComboBox _frecuencia = Ui.Combo(["quincenal", "mensual"]);
    private readonly CheckBox _auto = Ui.Casilla("Generar sola en cada período", false);
    private readonly Grilla _tramos = new(("desde", "Renta anual desde", 34, "N2"), ("impuesto_base", "Impuesto base", 33, "N2"), ("porcentaje", "% sobre el exceso", 33, "0.###"));
    private byte[]? _bytesLogo;

    public ConfiguracionVista()
    {
        _t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.Px(160)));
        _t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.Px(160)));
        _t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        Seccion("Identidad del negocio");
        Campo("Nombre del negocio *", _nombre); Campo("Eslogan", _eslogan);
        Campo("Propietario", _propietario); Campo("RUC", _ruc);
        Campo("Teléfono", _telefono); Campo("Correo", _email);
        Campo("Dirección", _direccion);
        var botones = Ui.Fila(Ui.Boton("Cambiar logo", Estilo.Primario, ElegirLogo), Ui.Boton("Quitar", Estilo.Neutro, () => PonerLogo(null)));
        botones.Dock = DockStyle.None;
        var logo = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
        logo.Controls.Add(_logo);
        logo.Controls.Add(botones);
        Campo("Logo", logo);
        Seccion("Facturas y documentos");
        Campo("Título de la factura", _titulo); Campo("Serie", _serie);
        Campo("Mensaje al pie", _pie); Campo("Avisar cuando el stock sea", _umbral);
        Seccion("Planilla");
        Campo("Frecuencia de pago", _frecuencia); Campo("Automática", _auto);
        Campo("INSS laboral %", _inss); Campo("INATEC %", _inatec);
        Campo("INSS patronal % (menos de 50 empleados)", _patMenor); Campo("INSS patronal % (50 o más empleados)", _patMayor);
        _tramos.Dock = DockStyle.None;
        _tramos.Size = new Size(Ui.Px(500), Ui.Px(220));
        _tramos.ReadOnly = false;
        _tramos.AllowUserToAddRows = _tramos.AllowUserToDeleteRows = _tramos.RowHeadersVisible = true;
        _tramos.RowHeadersWidth = Ui.Px(28);
        _tramos.SelectionMode = DataGridViewSelectionMode.RowHeaderSelect;
        Campo("Tabla de IR anual", _tramos, 3);

        var cuerpo = new Panel { AutoScroll = true };
        cuerpo.Controls.Add(_t);
        Ui.Apilar(this, Barra(Ui.Boton("Guardar cambios", Estilo.Guardar, Guardar), Ui.Etiqueta("El nombre, el logo y los textos se aplican en todas las pantallas y documentos.", 9f, color: Tema.TextoSuave)), cuerpo);
    }

    private void Seccion(string titulo)
    {
        var l = Ui.Etiqueta(titulo, 12f, FontStyle.Bold, Tema.Azul);
        l.Margin = new Padding(0, Ui.Px(14), 0, Ui.Px(6));
        _t.Controls.Add(l);
        _t.SetColumnSpan(l, 4);
    }

    private void Campo(string etiqueta, Control c, int columnas = 1)
    {
        var l = Ui.Etiqueta(etiqueta);
        l.MaximumSize = new Size(Ui.Px(152), 0);
        _t.Controls.Add(l);
        if (c is TextBox) c.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _t.Controls.Add(c);
        if (columnas > 1) _t.SetColumnSpan(c, columnas);
    }

    public override void Cargar()
    {
        var n = NegocioDAO.Obtener();
        (_nombre.Text, _eslogan.Text, _propietario.Text, _ruc.Text) = (n.Nombre, n.Eslogan ?? "", n.Propietario ?? "", n.Ruc ?? "");
        (_telefono.Text, _email.Text, _direccion.Text) = (n.Telefono ?? "", n.Email ?? "", n.Direccion ?? "");
        (_titulo.Text, _serie.Text, _pie.Text, _umbral.Value) = (n.TituloFactura, n.SerieFactura, n.PieFactura, n.UmbralStock);
        (_frecuencia.SelectedItem, _auto.Checked) = (n.PlanillaFrecuencia, n.PlanillaAutomatica);
        (_inss.Value, _patMenor.Value, _patMayor.Value, _inatec.Value) = (n.InssLaboral, n.InssPatronalMenor, n.InssPatronalMayor, n.Inatec);
        PonerLogo(n.Logo);
        var tramos = Db.Tabla("SELECT desde, impuesto_base, porcentaje FROM tramo_ir ORDER BY desde");
        tramos.AcceptChanges();     // así GetChanges solo devuelve lo que edite el usuario
        _tramos.DataSource = tramos;
    }

    private void PonerLogo(byte[]? datos)
    {
        _bytesLogo = datos;
        _logo.Image?.Dispose();
        _logo.Image = Recursos.Imagen(datos ?? Recursos.Bytes("logo.png"));
    }

    private void ElegirLogo()
    {
        using var d = new OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
        if (d.ShowDialog(this) == DialogResult.OK) Ui.Intentar(() => PonerLogo(Recursos.NormalizarLogo(d.FileName)));
    }

    private void Guardar()
    {
        if (!_tramos.EndEdit()) return;
        var tabla = (DataTable)_tramos.DataSource!;
        BindingContext![tabla].EndCurrentEdit();
        var ok = Ui.Intentar(() =>
        {
            var filas = tabla.Rows.Cast<DataRow>().Where(r => r.RowState != DataRowState.Deleted).ToList();
            if (filas.Any(r => r.ItemArray.Any(v => v is null or DBNull))) throw new InvalidOperationException("Complete todas las columnas de la tabla de IR.");
            var tramos = filas.Select(r => new TramoIr { Desde = (decimal)r["desde"], ImpuestoBase = (decimal)r["impuesto_base"], Porcentaje = (decimal)r["porcentaje"] }).ToList();
            if (tramos.Any(t => t.Desde < 0 || t.ImpuestoBase < 0 || t.Porcentaje is < 0 or > 100)) throw new InvalidOperationException("La tabla de IR tiene valores fuera de rango.");
            NegocioDAO.Guardar(new DatosNegocio
            {
                Nombre = Formato.Nulo(_nombre.Text) ?? throw new InvalidOperationException("Escriba el nombre del negocio."), Eslogan = Formato.Nulo(_eslogan.Text), Propietario = Formato.Nulo(_propietario.Text),
                Ruc = Formato.Nulo(_ruc.Text), Telefono = Formato.Nulo(_telefono.Text), Email = Formato.Nulo(_email.Text), Direccion = Formato.Nulo(_direccion.Text), Logo = _bytesLogo,
                TituloFactura = Formato.Nulo(_titulo.Text) ?? "FACTURA", SerieFactura = Formato.Nulo(_serie.Text) ?? "A", PieFactura = _pie.Text.Trim(), UmbralStock = (int)_umbral.Value,
                PlanillaFrecuencia = _frecuencia.Text, PlanillaAutomatica = _auto.Checked, InssLaboral = _inss.Value, InssPatronalMenor = _patMenor.Value, InssPatronalMayor = _patMayor.Value, Inatec = _inatec.Value
            });
            if (tabla.GetChanges() is not null)
            {
                PlanillaDAO.GuardarTramos(tramos);
                tabla.AcceptChanges();
            }
            Marca.Recargar();
        });
        if (ok) Ui.Info("Cambios guardados.");
    }
}
