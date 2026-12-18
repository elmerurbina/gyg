using GyG.Datos;
using GyG.Negocio;
using GyG.Presentacion.Vistas;

namespace GyG.Presentacion;

/// <summary>Ventana principal: menú según permisos, encabezado y módulo activo, con la marca del negocio.</summary>
public sealed class MainForm : Form
{
    public sealed record Modulo(string Nombre, char Icono, string[] Permisos, Func<Vista> Crear);

    public static readonly Modulo[] Modulos =
    [
        new("Inicio", '\uE80F', [], () => new InicioVista()),
        new("Ventas", '\uE7BF', [Permisos.VentasCrear, Permisos.Proformas], () => new VentasVista()),
        new("Facturas", '\uE8A5', [Permisos.VentasVer, Permisos.VentasCreditos], () => new FacturasVista()),
        new("Proformas", '\uE70B', [Permisos.Proformas], () => new ProformasVista()),
        new("Inventario", '\uE7B8', [Permisos.InventarioVer, Permisos.InventarioEditar], () => new InventarioVista()),
        new("Pedidos", '\uE896', [Permisos.PedidosVer, Permisos.PedidosGestionar], () => new PedidosVista()),
        new("Clientes", '\uE716', [Permisos.ClientesVer, Permisos.ClientesEditar], () => new ClientesVista()),
        new("Costos", '\uE8C7', [Permisos.CostosVer, Permisos.CostosGestionar], () => new CostosVista()),
        new("Empleados", '\uE779', [Permisos.EmpleadosVer, Permisos.EmpleadosGestionar], () => new EmpleadosVista()),
        new("Planilla", '\uE8EF', [Permisos.PlanillaVer, Permisos.PlanillaGestionar, Permisos.PlanillaAprobar], () => new PlanillaVista()),
        new("Contabilidad", '\uE9F9', [Permisos.Contabilidad], () => new ContabilidadVista()),
        new("Gráficos", '\uE9D2', [Permisos.Graficos], () => new GraficosVista()),
        new("Usuarios y roles", '\uE8D7', [Permisos.Usuarios], () => new UsuariosVista()),
        new("Auditoría", '\uE81C', [Permisos.Auditoria], () => new AuditoriaVista()),
        new("Mi negocio", '\uE713', [Permisos.Configuracion], () => new ConfiguracionVista()),
    ];

    private readonly Panel _contenido = new() { Dock = DockStyle.Fill, BackColor = Tema.Fondo };
    private readonly Label _titulo = new() { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = Tema.Fuente(15f, FontStyle.Bold), ForeColor = Tema.AzulOscuro, Padding = new Padding(Ui.Px(18), 0, 0, 0) };
    private readonly Label _negocio = new() { Dock = DockStyle.Top, Height = Ui.Px(44), TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, Font = Tema.Fuente(11f, FontStyle.Bold), UseMnemonic = false };
    private readonly PictureBox _logo = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
    private readonly Dictionary<string, Button> _botones = [];
    private readonly System.Windows.Forms.Timer _vigilante = new() { Interval = 5 * 60 * 1000 };

    public bool VolverAlLogin { get; private set; }

    public MainForm()
    {
        Icon = Ui.Icono;
        Font = Tema.Fuente();
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        var area = Screen.PrimaryScreen!.WorkingArea;
        Size = new Size(Math.Min(Ui.Px(1280), area.Width), Math.Min(Ui.Px(780), area.Height));
        MinimumSize = new Size(Math.Min(Ui.Px(1000), area.Width), Math.Min(Ui.Px(600), area.Height));
        WindowState = FormWindowState.Maximized;

        // Menú
        var lateral = new Panel { Dock = DockStyle.Left, Width = Ui.Px(206), BackColor = Tema.AzulOscuro };
        var menu = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(0, Ui.Px(6), 0, 0) };
        foreach (var m in Modulos.Where(m => m.Permisos.Length == 0 || Sesion.Puede(m.Permisos)))
        {
            var b = new Button
            {
                Text = "        " + m.Nombre, AccessibleName = m.Nombre, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, Size = new Size(Ui.Px(188), Ui.Px(35)), Margin = Padding.Empty,
                ForeColor = Color.White, BackColor = Tema.AzulOscuro, Font = Tema.Fuente(10f), Cursor = Cursors.Hand, Padding = new Padding(Ui.Px(12), 0, 0, 0), UseMnemonic = false
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Tema.Azul;
            b.Paint += (_, e) =>
            {
                using var f = new Font("Segoe MDL2 Assets", 12f);
                TextRenderer.DrawText(e.Graphics, m.Icono.ToString(), f, new Rectangle(Ui.Px(14), 0, Ui.Px(28), b.Height), Tema.Amarillo, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            };
            b.Click += (_, _) => Abrir(m.Nombre);
            _botones[m.Nombre] = b;
            menu.Controls.Add(b);
        }
        var marcoLogo = new Panel { Dock = DockStyle.Top, Height = Ui.Px(88), BackColor = Color.White, Padding = new Padding(Ui.Px(10)) };
        marcoLogo.Controls.Add(_logo);
        lateral.Controls.Add(menu);
        lateral.Controls.Add(new Label { Text = "Negocio+  ·  CodeTree", Dock = DockStyle.Bottom, Height = Ui.Px(26), ForeColor = Color.FromArgb(0xA9, 0xC4, 0xE4), Font = Tema.Fuente(8f), TextAlign = ContentAlignment.MiddleCenter });
        lateral.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Ui.Px(3), BackColor = Tema.Amarillo });
        lateral.Controls.Add(_negocio);
        lateral.Controls.Add(marcoLogo);

        // Encabezado
        var encabezado = new Panel { Dock = DockStyle.Top, Height = Ui.Px(56), BackColor = Color.White };
        var acciones = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, Padding = new Padding(0, Ui.Px(11), Ui.Px(8), 0) };
        acciones.Controls.Add(Ui.Etiqueta($"{Sesion.Nombre}  ({Sesion.Rol})", 9.5f, color: Tema.TextoSuave));
        acciones.Controls.Add(Ui.Boton("Contraseña", Estilo.Neutro, () => { if (new CambiarClaveForm().Mostrar(this)) Ui.Info("Contraseña actualizada."); }));
        acciones.Controls.Add(Ui.Boton("Cerrar sesión", Estilo.Neutro, Salir));
        encabezado.Controls.Add(_titulo);
        encabezado.Controls.Add(acciones);
        encabezado.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Tema.Borde });

        Controls.Add(_contenido);
        Controls.Add(encabezado);
        Controls.Add(lateral);

        Marca.Cambiada += AplicarMarca;
        AplicarMarca();
        _vigilante.Tick += async (_, _) => await VerificarSesion();
        _vigilante.Start();
        Shown += (_, _) =>
        {
            Abrir("Inicio");
            Ui.Intentar(() =>
            {
                if (PlanillaService.GenerarAutomatica())
                    Ui.Info("Se generó automáticamente el borrador de la planilla del período actual.\nRevíselo y apruébelo en el módulo Planilla.");
            });
        };
    }

    public void Abrir(string nombre)
    {
        var m = Modulos.First(x => x.Nombre == nombre);
        // Se crea cada vez: los datos siempre están al día y no quedan vistas en memoria.
        Vista? vista = null;
        Ui.Intentar(() => { vista = m.Crear(); vista.Cargar(); });
        if (vista is null) return;
        _contenido.SuspendLayout();
        while (_contenido.Controls.Count > 0) _contenido.Controls[0].Dispose();
        _contenido.Controls.Add(vista);
        _contenido.ResumeLayout();
        _titulo.Text = nombre;
        vista.SelectNextControl(null, true, true, true, false);
        foreach (var (n, b) in _botones) b.BackColor = n == nombre ? Tema.Azul : Tema.AzulOscuro;
    }

    private void AplicarMarca()
    {
        var n = Marca.Datos;
        Text = $"{n.Nombre} - Negocio+";
        _negocio.Text = n.Nombre;
        _logo.Image?.Dispose();
        _logo.Image = Recursos.Imagen(n.Logo ?? Recursos.Bytes("logo.png"));
    }

    /// <summary>Si la sesión venció o un administrador desactivó al usuario, se vuelve al inicio de sesión.</summary>
    private async Task VerificarSesion()
    {
        try
        {
            var vencida = await Task.Run(() => Db.Escalar<bool>("SELECT usuario_actual() IS NULL"));
            if (!vencida || IsDisposed || VolverAlLogin) return;
            _vigilante.Stop();
            Ui.Aviso("Su sesión terminó. Inicie sesión de nuevo.");
            Salir();
        }
        catch (Exception e) when (e is Npgsql.NpgsqlException or TimeoutException) { /* sin conexión: se reintenta en el próximo ciclo */ }
    }

    private void Salir()
    {
        VolverAlLogin = true;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Marca.Cambiada -= AplicarMarca;
            _vigilante.Dispose();
        }
        base.Dispose(disposing);
    }
}
