using System.Data;
using System.Diagnostics;
using GyG.Datos;
using GyG.Negocio;
using GyG.Utils;
using Npgsql;

namespace GyG.Presentacion;

/// <summary>Paleta de Negocio+: azul, verde y amarillo.</summary>
public static class Tema
{
    public static readonly Color Azul = Color.FromArgb(0x12, 0x57, 0xA8), AzulOscuro = Color.FromArgb(0x0B, 0x3D, 0x78), AzulClaro = Color.FromArgb(0xE8, 0xF0, 0xFA),
        Verde = Color.FromArgb(0x1E, 0x9E, 0x5A), VerdeClaro = Color.FromArgb(0xE3, 0xF5, 0xEA),
        Amarillo = Color.FromArgb(0xF9, 0xC2, 0x2E), AmarilloClaro = Color.FromArgb(0xFE, 0xF4, 0xD3),
        Fondo = Color.FromArgb(0xF4, 0xF7, 0xFB), Texto = Color.FromArgb(0x1B, 0x27, 0x33), TextoSuave = Color.FromArgb(0x5B, 0x67, 0x75), Borde = Color.FromArgb(0xD0, 0xDA, 0xE6);

    public static Font Fuente(float puntos = 9.75f, FontStyle estilo = FontStyle.Regular) => new("Segoe UI", puntos, estilo);
}

public enum Estilo { Primario, Guardar, Eliminar, Neutro }

public static class Ui
{
    private static readonly float Escala = ObtenerEscala();
    private static float ObtenerEscala()
    {
        using var g = Graphics.FromHwnd(IntPtr.Zero);
        return g.DpiX / 96f;
    }

    /// <summary>Convierte medidas pensadas a 96 ppp a la escala de la pantalla.</summary>
    public static int Px(int v) => (int)Math.Round(v * Escala);

    private static Icon? _icono;
    public static Icon Icono => _icono ??= new Icon(new MemoryStream(Recursos.Bytes("negocioplus.ico")));

    // Reemplazables en las pruebas, que no pueden responder ventanas.
    public static Action<string, MessageBoxIcon> Mostrar { get; set; } = (t, i) => MessageBox.Show(t, "Negocio+", MessageBoxButtons.OK, i);
    public static Func<string, bool> Preguntar { get; set; } =
        t => MessageBox.Show(t, "Negocio+", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    public static void Info(string t) => Mostrar(t, MessageBoxIcon.Information);
    public static void Aviso(string t) => Mostrar(t, MessageBoxIcon.Warning);

    /// <summary>Ejecuta la acción y muestra un mensaje claro si falla. Devuelve si terminó bien.</summary>
    public static bool Intentar(Action accion)
    {
        var cursor = Cursor.Current;
        Cursor.Current = Cursors.WaitCursor;
        try
        {
            accion();
            return true;
        }
        catch (Exception e)
        {
            Cursor.Current = cursor;
            Aviso(MensajeDe(e));
            return false;
        }
        finally { Cursor.Current = cursor; }
    }

    public static string MensajeDe(Exception e)
    {
        switch (e)
        {
            case PostgresException p:
                return p.SqlState switch
                {
                    "P0001" => p.MessageText,
                    "42501" => "Su usuario no tiene permiso para esta operación.",
                    "23503" => "No se puede eliminar: tiene registros relacionados.",
                    "23505" => "Ya existe un registro con esos datos.",
                    "23514" or "23502" => "Hay datos incompletos o fuera de rango. Revise el formulario.",
                    "22003" => "Uno de los montos es demasiado grande.",
                    "28P01" or "28000" => "El servidor rechazó el usuario o la contraseña de la conexión.",
                    _ => $"La base de datos rechazó la operación: {p.MessageText}"
                };
            case NpgsqlException or TimeoutException:
                return "No hay conexión con el servidor de datos. Verifique que Docker esté encendido (servidor local) o su internet (nube).\n\nDetalle: " + (e.InnerException ?? e).Message;
            case InvalidOperationException or InvalidDataException or IOException or UnauthorizedAccessException:
                return e.Message;
            default:
                Registrar(e);
                return "Ocurrió un error inesperado: " + e.Message;
        }
    }

    public static void Registrar(Exception e)
    {
        try
        {
            Directory.CreateDirectory(ConfiguracionConexion.Carpeta);
            File.AppendAllText(Path.Combine(ConfiguracionConexion.Carpeta, "errores.log"), $"{DateTime.Now:s} {e}\n\n");
        }
        catch (IOException) { Debug.WriteLine(e); }
    }

    // ---------- Controles ----------
    public static Button Boton(string texto, Estilo estilo, Action clic)
    {
        var (fondo, letra) = estilo switch
        {
            Estilo.Primario => (Tema.Azul, Color.White),
            Estilo.Guardar => (Tema.Verde, Color.White),
            Estilo.Eliminar => (Tema.Amarillo, Tema.Texto),
            _ => (Color.White, Tema.Azul)
        };
        var b = new Button
        {
            Text = texto, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(Px(84), Px(34)), Padding = new Padding(Px(8), 0, Px(8), 0),
            FlatStyle = FlatStyle.Flat, BackColor = fondo, ForeColor = letra, Font = Tema.Fuente(9.5f, FontStyle.Bold), Margin = new Padding(0, 0, Px(8), Px(6)),
            Cursor = Cursors.Hand, UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderColor = estilo == Estilo.Neutro ? Tema.Borde : fondo;
        b.FlatAppearance.MouseOverBackColor = estilo == Estilo.Neutro ? Tema.AzulClaro : ControlPaint.Dark(fondo, 0.02f);
        b.Click += (_, _) => clic();
        return b;
    }

    public static Label Etiqueta(string texto, float puntos = 9.75f, FontStyle estilo = FontStyle.Regular, Color? color = null) => new()
    {
        Text = texto, AutoSize = true, Font = Tema.Fuente(puntos, estilo), ForeColor = color ?? Tema.Texto, Margin = new Padding(0, Px(7), Px(6), Px(4)), UseMnemonic = false
    };

    public static TextBox Texto(string? valor = "", int maximo = 200, bool multilinea = false, string pista = "", int ancho = 240) => new()
    {
        Text = valor ?? "", MaxLength = maximo, Multiline = multilinea, PlaceholderText = pista, Width = Px(ancho), Height = Px(multilinea ? 58 : 27),
        ScrollBars = multilinea ? ScrollBars.Vertical : ScrollBars.None, Margin = new Padding(0, Px(3), Px(8), Px(6))
    };

    public static TextBox Clave(string pista = "")
    {
        var t = Texto(maximo: 72, pista: pista);
        t.UseSystemPasswordChar = true;
        return t;
    }

    public static NumericUpDown Numero(decimal valor = 0, int decimales = 2, decimal maximo = 99_999_999, decimal minimo = 0, int ancho = 140)
    {
        var n = new NumericUpDown
        {
            DecimalPlaces = decimales, Minimum = minimo, Maximum = maximo, ThousandsSeparator = true, Width = Px(ancho), Margin = new Padding(0, Px(3), Px(8), Px(6)),
            TextAlign = HorizontalAlignment.Right, Value = Math.Clamp(valor, minimo, maximo)
        };
        n.Enter += (_, _) => n.Select(0, n.Text.Length);
        return n;
    }

    public static ComboBox Combo<T>(IEnumerable<T> items, Func<T, bool>? seleccion = null, bool editable = false, int ancho = 200) where T : notnull
    {
        var c = new ComboBox { DropDownStyle = editable ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList, Width = Px(ancho), Margin = new Padding(0, Px(3), Px(8), Px(6)) };
        if (editable)
        {
            c.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            c.AutoCompleteSource = AutoCompleteSource.ListItems;
        }
        var lista = items.ToList();
        c.Items.AddRange([.. lista.Cast<object>()]);
        c.SelectedIndex = seleccion is null ? (editable || lista.Count == 0 ? -1 : 0) : lista.FindIndex(x => seleccion(x));
        return c;
    }

    public static DateTimePicker Fecha(DateTime? valor, bool opcional = false)
    {
        var f = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", ShowCheckBox = opcional, Width = Px(opcional ? 145 : 125), Value = valor ?? DateTime.Today,
            Margin = new Padding(0, Px(3), Px(8), Px(6))
        };
        if (opcional) f.Checked = valor.HasValue;
        return f;
    }

    public static CheckBox Casilla(string texto, bool valor) => new() { Text = texto, Checked = valor, AutoSize = true, Margin = new Padding(0, Px(6), Px(8), Px(6)) };

    public static FlowLayoutPanel Fila(params Control[] controles)
    {
        var f = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, WrapContents = true, Margin = Padding.Empty, Padding = new Padding(0, 0, 0, Px(4)) };
        f.Controls.AddRange(controles);
        return f;
    }

    /// <summary>Apila controles de arriba a abajo; el último ocupa el espacio restante.</summary>
    public static void Apilar(Control contenedor, params Control[] controles)
    {
        contenedor.SuspendLayout();
        for (var i = controles.Length - 1; i >= 0; i--)      // el acoplamiento procesa desde el último agregado
        {
            controles[i].Dock = i == controles.Length - 1 ? DockStyle.Fill : DockStyle.Top;
            contenedor.Controls.Add(controles[i]);
        }
        contenedor.ResumeLayout();
    }

    public static Panel Tarjeta(string titulo, string valor, Color color, string detalle = "")
    {
        var p = new Panel { Size = new Size(Px(204), Px(88)), BackColor = Color.White, Margin = new Padding(0, 0, Px(12), Px(10)) };
        p.Controls.Add(new Label { Text = detalle, Dock = DockStyle.Fill, ForeColor = Tema.TextoSuave, Font = Tema.Fuente(8.5f), Padding = new Padding(Px(14), 0, 0, 0), UseMnemonic = false });
        p.Controls.Add(new Label { Text = valor, Dock = DockStyle.Top, Height = Px(32), ForeColor = Tema.Texto, Font = Tema.Fuente(14f, FontStyle.Bold), Padding = new Padding(Px(12), 0, 0, 0), UseMnemonic = false, AutoEllipsis = true });
        p.Controls.Add(new Label { Text = titulo, Dock = DockStyle.Top, Height = Px(27), ForeColor = Tema.TextoSuave, Font = Tema.Fuente(9f), Padding = new Padding(Px(14), Px(8), 0, 0), UseMnemonic = false });
        p.Controls.Add(new Panel { Dock = DockStyle.Left, Width = Px(5), BackColor = color });
        return p;
    }

    public static void Tarjetas(FlowLayoutPanel contenedor, params Panel[] tarjetas)
    {
        contenedor.SuspendLayout();
        while (contenedor.Controls.Count > 0) contenedor.Controls[0].Dispose();
        contenedor.Controls.AddRange(tarjetas);
        contenedor.ResumeLayout();
    }

    /// <summary>Ventana secundaria con el estilo común.</summary>
    public static void Preparar(Form f, string titulo, int ancho, int alto)
    {
        f.Text = titulo;
        f.Icon = Icono;
        f.Font = Tema.Fuente();
        f.ForeColor = Tema.Texto;
        f.BackColor = Tema.Fondo;
        f.AutoScaleMode = AutoScaleMode.None;
        f.ClientSize = new Size(Px(ancho), Px(alto));
        f.Padding = new Padding(Px(14));
        f.StartPosition = FormStartPosition.CenterParent;
        f.MinimizeBox = f.ShowInTaskbar = false;
    }

    public static void ExportarCsv(DataGridView g, string nombre)
    {
        if (g.Rows.Count == 0) { Info("No hay datos para exportar."); return; }
        using var d = new SaveFileDialog { Filter = "CSV (Excel)|*.csv", FileName = $"{nombre}_{DateTime.Now:yyyyMMdd}.csv" };
        if (d.ShowDialog() != DialogResult.OK) return;
        if (Intentar(() => Formato.GuardarCsv(d.FileName, Csv(g)))) Info("Archivo guardado.");
    }

    internal static string Csv(DataGridView g)
    {
        var cols = g.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList();
        return Formato.Csv(cols.Select(c => c.HeaderText), g.Rows.Cast<DataGridViewRow>().Select(r => cols.Select(c => r.Cells[c.Index].Value)));
    }
}

/// <summary>Tabla con el estilo de la aplicación.</summary>
public sealed class Grilla : DataGridView
{
    /// <summary>Devuelve el color de fondo de una fila según sus datos, o null.</summary>
    public Func<DataGridViewRow, Color?>? Resaltar { get; set; }

    public Grilla(params (string Campo, string Titulo, int Peso, string Formato)[] columnas)
    {
        DoubleBuffered = true;
        AutoGenerateColumns = AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = RowHeadersVisible = MultiSelect = false;
        ReadOnly = true;
        SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        BackgroundColor = Color.White;
        BorderStyle = BorderStyle.None;
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        GridColor = Tema.Borde;
        EnableHeadersVisualStyles = false;
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        ColumnHeadersHeight = Ui.Px(36);
        ColumnHeadersDefaultCellStyle = new()
        {
            BackColor = Tema.Azul, ForeColor = Color.White, SelectionBackColor = Tema.Azul, SelectionForeColor = Color.White, Font = Tema.Fuente(9.25f, FontStyle.Bold),
            Padding = new Padding(Ui.Px(4), 0, 0, 0), Alignment = DataGridViewContentAlignment.MiddleLeft, WrapMode = DataGridViewTriState.False
        };
        DefaultCellStyle = new()
        {
            ForeColor = Tema.Texto, BackColor = Color.White, SelectionBackColor = Color.FromArgb(0xCF, 0xE1, 0xF7), SelectionForeColor = Tema.Texto,
            Padding = new Padding(Ui.Px(4), 0, Ui.Px(4), 0), Font = Tema.Fuente(9.25f)
        };
        RowTemplate.Height = Ui.Px(30);
        Dock = DockStyle.Fill;
        foreach (var (campo, titulo, peso, formato) in columnas)
        {
            var c = new DataGridViewTextBoxColumn { DataPropertyName = campo, Name = campo, HeaderText = titulo, FillWeight = peso, MinimumWidth = Ui.Px(48) };
            if (formato != "") c.DefaultCellStyle = new DataGridViewCellStyle { Format = formato };
            if (formato.StartsWith('C') || formato.StartsWith('N') || formato.StartsWith('0'))
            {
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            Columns.Add(c);
        }
        CellFormatting += (_, e) =>
        {
            if (e.Value is bool b) { e.Value = b ? "Sí" : "No"; e.FormattingApplied = true; }
            if (e.RowIndex >= 0 && Resaltar?.Invoke(Rows[e.RowIndex]) is { } color) e.CellStyle!.BackColor = color;
        };
        DataError += (_, e) =>
        {
            e.ThrowException = false;
            if (!ReadOnly) { e.Cancel = true; Ui.Aviso("Escriba un número válido."); }
        };
    }

    /// <summary>Recarga los datos conservando la fila y el desplazamiento.</summary>
    public void Enlazar(object datos)
    {
        var fila = CurrentRow?.Index ?? -1;
        var tope = FirstDisplayedScrollingRowIndex;
        DataSource = datos;
        if (fila >= 0 && fila < Rows.Count && Columns.GetFirstColumn(DataGridViewElementStates.Visible) is { } col) CurrentCell = Rows[fila].Cells[col.Index];
        if (tope >= 0 && tope < Rows.Count)
        {
            try { FirstDisplayedScrollingRowIndex = tope; }
            catch (InvalidOperationException) { /* sin espacio visible */ }
        }
    }

    public T? Actual<T>() where T : class => CurrentRow?.DataBoundItem as T;
    public object? Valor(string campo) => CurrentRow?.DataBoundItem is DataRowView r ? r[campo] : null;
    public int? IdActual => Valor("id") is { } v and not DBNull ? Convert.ToInt32(v) : null;

    public void AlDobleClic(Action a) => CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) a(); };
}

/// <summary>Base de cada módulo: barra de acciones y contenido.</summary>
public abstract class Vista : UserControl
{
    protected Vista()
    {
        Dock = DockStyle.Fill;
        BackColor = Tema.Fondo;
        Font = Tema.Fuente();
        ForeColor = Tema.Texto;
        Padding = new Padding(Ui.Px(20), Ui.Px(16), Ui.Px(20), Ui.Px(16));
        AutoScaleMode = AutoScaleMode.None;
    }

    /// <summary>Carga o refresca los datos. La llama la ventana principal al mostrar la vista.</summary>
    public abstract void Cargar();

    protected void Recargar() => Ui.Intentar(Cargar);
    protected static Button? Si(bool condicion, Button b) => condicion ? b : null;
    protected static FlowLayoutPanel Barra(params Control?[] c) => Ui.Fila([.. c.OfType<Control>()]);

    protected static (DateTimePicker Desde, DateTimePicker Hasta) Rango(Action cambio)
    {
        var d = Ui.Fecha(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1));
        var h = Ui.Fecha(DateTime.Today);
        d.ValueChanged += (_, _) => cambio();
        h.ValueChanged += (_, _) => cambio();
        return (d, h);
    }

    /// <summary>Espera a que se deje de escribir antes de buscar.</summary>
    protected void AlEscribir(TextBox t, Action accion)
    {
        var timer = new System.Windows.Forms.Timer { Interval = 300 };
        timer.Tick += (_, _) => { timer.Stop(); accion(); };
        t.TextChanged += (_, _) => { timer.Stop(); timer.Start(); };
        Disposed += (_, _) => timer.Dispose();
    }

    protected static int? Seleccionado(Grilla g)
    {
        if (g.IdActual is { } id) return id;
        Ui.Info("Seleccione primero un registro de la lista.");
        return null;
    }
}

/// <summary>Formulario de captura: se agregan campos y se define qué hace Guardar.</summary>
public class DialogoEdicion : Form
{
    private readonly TableLayoutPanel _campos;
    private readonly int _ancho;
    protected readonly FlowLayoutPanel Botones;
    public Action Guardar { get; set; } = () => { };

    public DialogoEdicion(string titulo, string textoGuardar = "Guardar", int ancho = 470)
    {
        Ui.Preparar(this, titulo, ancho, 200);
        _ancho = Ui.Px(ancho);
        Padding = Padding.Empty;
        BackColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;

        _campos = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Dock = DockStyle.Top, Padding = new Padding(Ui.Px(18), Ui.Px(14), Ui.Px(14), Ui.Px(6)) };
        _campos.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.Px(150)));
        _campos.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Botones = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Ui.Px(54), FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, Ui.Px(10), Ui.Px(8), 0), BackColor = Tema.Fondo };
        var ok = Ui.Boton(textoGuardar, Estilo.Guardar, Aceptar);
        var cancelar = Ui.Boton("Cancelar", Estilo.Neutro, () => DialogResult = DialogResult.Cancel);
        Botones.Controls.Add(ok);
        Botones.Controls.Add(cancelar);
        var cuerpo = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        cuerpo.Controls.Add(_campos);
        Controls.Add(cuerpo);
        Controls.Add(Botones);
        AcceptButton = ok;
        CancelButton = cancelar;
    }

    public void Aceptar()
    {
        if (Ui.Intentar(Guardar)) DialogResult = DialogResult.OK;
    }

    public T Campo<T>(string etiqueta, T control) where T : Control
    {
        var l = Ui.Etiqueta(etiqueta);
        l.MaximumSize = new Size(Ui.Px(146), 0);
        _campos.Controls.Add(l);
        if (control is TextBox or ComboBox or CheckedListBox) control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _campos.Controls.Add(control);
        return control;
    }

    public void Nota(string texto, Color? color = null)
    {
        var l = Ui.Etiqueta(texto, 9f, FontStyle.Regular, color ?? Tema.TextoSuave);
        l.MaximumSize = new Size(_ancho - Ui.Px(40), 0);
        _campos.Controls.Add(l);
        _campos.SetColumnSpan(l, 2);
    }

    protected override void OnLoad(EventArgs e)
    {
        var maximo = Screen.FromControl(this).WorkingArea.Height - Ui.Px(60);
        ClientSize = new Size(_ancho, Math.Min(_campos.GetPreferredSize(new Size(_ancho, 0)).Height + Botones.Height + Ui.Px(6), maximo));
        base.OnLoad(e);
        // Posición explícita: sin ventana dueña visible, CenterParent usa la ventana anterior, que ya se ocultó.
        var marco = Owner is { Visible: true } ? Owner.Bounds : Screen.PrimaryScreen!.WorkingArea;
        StartPosition = FormStartPosition.Manual;
        var area = Screen.FromRectangle(marco).WorkingArea;
        Location = new Point(Math.Clamp(marco.X + (marco.Width - Width) / 2, area.Left, Math.Max(area.Left, area.Right - Width)),
            Math.Clamp(marco.Y + (marco.Height - Height) / 2, area.Top, Math.Max(area.Top, area.Bottom - Height)));
    }

    public bool Mostrar(IWin32Window? dueno)
    {
        using (this) return ShowDialog(dueno) == DialogResult.OK;
    }

    /// <summary>Pide un texto corto.</summary>
    public static string? Pedir(IWin32Window dueno, string titulo, string etiqueta, string valor = "")
    {
        var d = new DialogoEdicion(titulo);
        var t = d.Campo(etiqueta, Ui.Texto(valor, 100));
        string? r = null;
        d.Guardar = () => r = Formato.Nulo(t.Text) ?? throw new InvalidOperationException($"Escriba: {etiqueta.ToLower()}.");
        return d.Mostrar(dueno) ? r : null;
    }
}
