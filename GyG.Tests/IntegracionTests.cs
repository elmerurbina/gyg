using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using System.Windows.Forms;
using GyG.Datos;
using GyG.Entidades;
using GyG.Negocio;
using GyG.Presentacion;
using GyG.Presentacion.Vistas;
using GyG.Utils;
using Npgsql;

namespace GyG.Tests;

/// <summary>
/// Pruebas contra un PostgreSQL real. Se activan con NEGOCIOPLUS_PRUEBAS = ruta de un archivo de conexión.
/// El nombre de la base debe contener "prueba": las pruebas crean datos y nunca deben correr sobre un negocio real.
/// </summary>
public sealed class BaseDePruebas : IDisposable
{
    public const string Admin = "admin", Clave = "ClaveSegura1", Temporal = "Temporal123", ClaveRol = "ClaveDeRol1";
    public static readonly string[] Roles = ["Gerente", "Cajero", "Bodeguero", "Contador"];
    public bool Activa { get; }
    public string Sufijo { get; } = DateTime.Now.ToString("HHmmssfff");

    public BaseDePruebas()
    {
        Formato.Configurar();
        if (Environment.GetEnvironmentVariable("NEGOCIOPLUS_PRUEBAS") is not { Length: > 0 } ruta) return;
        var c = ConfiguracionConexion.DesdeJson(File.ReadAllText(ruta));
        if (!c.Base.Contains("prueba")) throw new InvalidOperationException("La base de pruebas debe llamarse \"...prueba...\".");
        Environment.SetEnvironmentVariable("NEGOCIOPLUS_CONFIG_DIR", Path.Combine(Path.GetTempPath(), "NegocioPlusPruebas"));
        Conexion.Configurar(c);
        Conexion.Verificar();
        if (UsuariosDAO.RequiereConfiguracion()) UsuariosDAO.ConfiguracionInicial("Comercial Prueba", Admin, "Administración General", Clave);
        Marca.Recargar();
        Sesion.Iniciar(Admin, Clave);
        var existentes = UsuariosDAO.Listar().Rows.Cast<System.Data.DataRow>().Select(r => (string)r["username"]).ToHashSet();
        foreach (var r in UsuariosDAO.Roles().Where(r => Roles.Contains(r.Nombre) && !existentes.Contains(r.Nombre.ToLower())))
        {
            UsuariosDAO.Guardar(new Usuario { Username = r.Nombre.ToLower(), NombreCompleto = $"Persona {r.Nombre}", IdRol = r.Id }, Temporal);
            Sesion.Iniciar(r.Nombre.ToLower(), Temporal);
            Assert.True(Sesion.DebeCambiarClave);
            UsuariosDAO.CambiarMiClave(Temporal, ClaveRol);
            Sesion.Iniciar(Admin, Clave);
        }
        Activa = true;
    }

    public void Como(string usuario)
    {
        Skip.IfNot(Activa, "Defina NEGOCIOPLUS_PRUEBAS para ejecutar las pruebas con base de datos.");
        Sesion.Iniciar(usuario.ToLower(), usuario == Admin ? Clave : ClaveRol);
    }

    public Producto Producto(string nombre, int stock, decimal costo = 60, decimal precio = 100, decimal iva = 15, decimal descuento = 0)
    {
        var codigo = Guid.NewGuid().ToString("N")[..12];
        InventarioDAO.Guardar(new Producto { Nombre = nombre, Codigo = codigo, Stock = stock, PrecioInventario = costo, PrecioVenta = precio, Iva = iva, Descuento = descuento, Categoria = "General" });
        return InventarioDAO.PorCodigo(codigo)!;
    }

    public void Dispose()
    {
        if (Activa) Sesion.Cerrar();
        NpgsqlConnection.ClearAllPools();
    }
}

public class IntegracionTests(BaseDePruebas bd) : IClassFixture<BaseDePruebas>
{
    private static int Stock(Producto p) => InventarioDAO.PorCodigo(p.Codigo!)!.Stock;

    [SkippableFact]
    public void Venta_descuenta_el_stock_una_sola_vez_y_cuadra_con_el_carrito()
    {
        bd.Como(BaseDePruebas.Admin);
        var p = bd.Producto("Martillo", 10, 60, 150, 15, 10);
        var id = VentasDAO.Registrar("Ana", "8888", "León", "contado", [(p.Id, 3)]);
        Assert.Equal(7, Stock(p));
        var f = VentasDAO.Obtener(id);
        var carrito = new ProductoCarrito { Cantidad = 3, PrecioUnitario = p.PrecioVenta, IVA = p.Iva, Descuento = p.Descuento };
        Assert.Equal((carrito.Base, carrito.MontoDescuento, carrito.MontoIva, carrito.Subtotal), (f.Subtotal, f.Descuento, f.Iva, f.Total));
        Assert.Equal("Stock insuficiente de \"Martillo\": hay 7 y se solicitan 8.",
            Assert.Throws<PostgresException>(() => VentasDAO.Registrar("Ana", "8888", "", "contado", [(p.Id, 8)])).MessageText);
        Assert.Equal(7, Stock(p));
    }

    [SkippableFact]
    public void Credito_exige_telefono_y_se_puede_pagar()
    {
        bd.Como(BaseDePruebas.Admin);
        var p = bd.Producto("Clavos", 5);
        Assert.Throws<PostgresException>(() => VentasDAO.Registrar("Luis", "", "", "credito", [(p.Id, 1)]));
        var id = VentasDAO.Registrar("Luis", "7777", "", "credito", [(p.Id, 1)]);
        Assert.Contains(VentasDAO.Historial(DateTime.Today, DateTime.Today, id.ToString(), true).Rows.Cast<System.Data.DataRow>(), r => (int)r["id"] == id);
        VentasDAO.PagarCredito(id);
        Assert.Empty(VentasDAO.Historial(DateTime.Today, DateTime.Today, id.ToString(), true).Rows);
        Assert.Throws<PostgresException>(() => VentasDAO.PagarCredito(id));
    }

    [SkippableFact]
    public void Proforma_conserva_el_precio_y_solo_se_convierte_una_vez()
    {
        bd.Como(BaseDePruebas.Admin);
        var p = bd.Producto("Pintura", 5, 60, 100, 0);
        var id = ProformasDAO.Registrar("Marta", "", "", [(p.Id, 2)]);
        Assert.Equal(5, Stock(p));
        p.PrecioVenta = 500;
        InventarioDAO.Guardar(p);
        Assert.Equal(200, VentasDAO.Obtener(ProformasDAO.Completar(id, "contado")).Total);
        Assert.Equal(3, Stock(p));
        Assert.Throws<PostgresException>(() => ProformasDAO.Completar(id, "contado"));
    }

    [SkippableFact]
    public void Pedido_suma_existencias_al_recibirse()
    {
        bd.Como(BaseDePruebas.Admin);
        var p = bd.Producto("Cemento", 1);
        PedidosDAO.GuardarProveedor(new Proveedor { Nombre = "Proveedor " + bd.Sufijo });
        var prov = PedidosDAO.Proveedores().First(x => x.Nombre.EndsWith(bd.Sufijo));
        var id = PedidosDAO.Crear(prov.Id, [new(p.Id, 12, 60, 100)]);
        Assert.Equal(1, Stock(p));
        PedidosDAO.Recibir(id);
        Assert.Equal(13, Stock(p));
        Assert.Throws<PostgresException>(() => PedidosDAO.Recibir(id));
        Assert.Equal("23503", Assert.Throws<PostgresException>(() => PedidosDAO.EliminarProveedor(prov.Id)).SqlState);
    }

    [SkippableFact]
    public void Editar_producto_no_pisa_una_venta_simultanea()
    {
        bd.Como(BaseDePruebas.Admin);
        var p = bd.Producto("Cinta", 10);
        VentasDAO.Registrar("", "", "", "contado", [(p.Id, 4)]);      // otro cajero vende mientras el producto está abierto
        p.Nombre = "Cinta aislante";
        InventarioDAO.Guardar(p, 5);
        Assert.Equal(11, Stock(p));
    }

    [SkippableFact]
    public void Planilla_completa_registra_el_costo_y_queda_congelada()
    {
        bd.Como(BaseDePruebas.Admin);
        if (EmpleadosDAO.Listar(true).Count == 0)
        {
            EmpleadosDAO.Guardar(new Empleado { Nombre = "Carla Rivas", Cargo = "Cajera", Cedula = "001-010190-0001A", SalarioMensual = 20000, FechaIngreso = new(2020, 1, 1) });
            EmpleadosDAO.Guardar(new Empleado { Nombre = "Mario López", Cargo = "Bodeguero", SalarioMensual = 9000, FechaIngreso = new(2021, 5, 3) });
        }
        // Un período libre por corrida, siempre posterior a los ya usados.
        var ultimo = PlanillaDAO.Listar().Rows.Cast<System.Data.DataRow>().Select(r => (DateTime)r["periodo_fin"]).Append(new DateTime(2022, 1, 1)).Where(d => d < new DateTime(2026, 1, 1)).Max();
        var id = PlanillaService.Generar(ultimo.AddDays(1));
        var p = PlanillaDAO.Obtener(id);
        Assert.Throws<InvalidOperationException>(() => PlanillaService.Generar(p.PeriodoInicio));
        var lineas = PlanillaDAO.Lineas(id);
        Assert.Equal(EmpleadosDAO.DelPeriodo(p.PeriodoInicio, p.PeriodoFin).Count, lineas.Count);
        var l = lineas[0];
        l.HorasExtra = 4;
        CalculoPlanilla.Calcular(l, PlanillaService.Parametros(p.Frecuencia, lineas.Count));
        PlanillaDAO.ActualizarLinea(l);
        var costo = PlanillaDAO.Lineas(id).Sum(x => x.TotalDevengado + x.InssPatronal + x.Inatec);

        PlanillaDAO.Aprobar(id);
        var gasto = Assert.Single(CostosDAO.Listar(p.PeriodoFin, p.PeriodoFin, null).Rows.Cast<System.Data.DataRow>(), r => (bool)r["de_planilla"]);
        Assert.Equal(costo, (decimal)gasto["monto"]);
        Assert.Throws<InvalidOperationException>(() => PlanillaDAO.ActualizarLinea(l));
        Assert.Throws<InvalidOperationException>(() => PlanillaDAO.Eliminar(id));
        Assert.Throws<InvalidOperationException>(() => CostosDAO.Eliminar((int)gasto["id"]));
        var pagina = PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(Documentos.Planilla(id)), PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import).Pages[0];
        Assert.True(pagina.Width.Point > pagina.Height.Point, "La planilla debe salir horizontal: si no, se cortan las columnas.");
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(Documentos.Colillas(id), 0, 4));
    }

    [SkippableFact]
    public void Planilla_automatica_se_genera_una_vez()
    {
        bd.Como(BaseDePruebas.Admin);
        var n = NegocioDAO.Obtener();
        if (EmpleadosDAO.Listar(true).Count == 0) EmpleadosDAO.Guardar(new Empleado { Nombre = "Carla Rivas", Cargo = "Cajera", SalarioMensual = 20000, FechaIngreso = new(2020, 1, 1) });
        var (i, f) = CalculoPlanilla.Periodo(DateTime.Today, n.PlanillaFrecuencia);
        if (PlanillaDAO.Traslape(i, f) is { EsBorrador: true } previa) PlanillaDAO.Eliminar(previa.Id);
        n.PlanillaAutomatica = true;
        NegocioDAO.Guardar(n);
        Marca.Recargar();
        Assert.True(PlanillaService.GenerarAutomatica());
        Assert.False(PlanillaService.GenerarAutomatica());
        n.PlanillaAutomatica = false;
        NegocioDAO.Guardar(n);
        Marca.Recargar();
    }

    [SkippableFact]
    public void Costos_mensuales_no_se_duplican()
    {
        bd.Como(BaseDePruebas.Admin);
        var cat = CostosDAO.Categorias().First(c => c.Nombre == "Alquiler").Id!.Value;
        CostosDAO.Guardar(new Gasto { Fecha = DateTime.Today.AddMonths(-1), IdCategoria = cat, Descripcion = "Alquiler " + bd.Sufijo, Monto = 5000, Recurrente = true });
        Assert.True(CostosDAO.GenerarRecurrentes(DateTime.Today) >= 1);
        Assert.Equal(0, CostosDAO.GenerarRecurrentes(DateTime.Today));
    }

    [SkippableFact]
    public void Los_permisos_los_aplica_la_base_de_datos()
    {
        bd.Como(BaseDePruebas.Admin);
        var p = bd.Producto("Serrucho", 3);
        bd.Como("Cajero");
        Assert.False(Sesion.Puede(Permisos.CostosVer));
        Assert.Throws<InvalidOperationException>(() => InventarioDAO.Guardar(p, 100));       // RLS: 0 filas
        Assert.Throws<PostgresException>(() => InventarioDAO.Guardar(new Producto { Nombre = "X" }));
        Assert.Empty(EmpleadosDAO.Listar(false));
        Assert.Empty(AuditoriaDAO.Buscar(DateTime.Today, DateTime.Today, null, null, null).Rows);
        Assert.Throws<PostgresException>(() => UsuariosDAO.GuardarRol(null, "Mío", null, [Permisos.Usuarios]));
        Assert.Throws<InvalidOperationException>(() => NegocioDAO.Guardar(Marca.Datos));
        Assert.True(VentasDAO.Registrar("", "", "", "contado", [(p.Id, 1)]) > 0);
        bd.Como("Bodeguero");
        Assert.Throws<PostgresException>(() => VentasDAO.Registrar("", "", "", "contado", [(p.Id, 1)]));
        InventarioDAO.Guardar(InventarioDAO.PorCodigo(p.Codigo!)!, 5);
    }

    [SkippableFact]
    public void La_auditoria_identifica_a_quien_hizo_el_cambio()
    {
        bd.Como(BaseDePruebas.Admin);
        var p = bd.Producto("Auditado", 3);
        bd.Como("Bodeguero");
        p.PrecioVenta = 999;
        InventarioDAO.Guardar(p);
        bd.Como(BaseDePruebas.Admin);
        var fila = AuditoriaDAO.Buscar(DateTime.Today, DateTime.Today, "bodeguero", "producto", "MODIFICAR").Rows.Cast<System.Data.DataRow>().First(r => (string)r["registro_id"] == p.Id.ToString());
        Assert.Contains("999", (string)fila["despues"]);
        Assert.Contains("100", (string)fila["antes"]);
    }

    [SkippableFact]
    public void Reportes_cuadran_con_los_movimientos()
    {
        bd.Como(BaseDePruebas.Admin);
        var antes = ReportesDAO.EstadoResultados(DateTime.Today, DateTime.Today);
        var p = bd.Producto("Reporte", 10, 40, 100, 15, 10);
        VentasDAO.Registrar("", "", "", "contado", [(p.Id, 2)]);
        var r = ReportesDAO.EstadoResultados(DateTime.Today, DateTime.Today);
        Assert.Equal((180m, 27m, 80m), (r.Ventas - antes.Ventas, r.IvaCobrado - antes.IvaCobrado, r.CostoVentas - antes.CostoVentas));
    }
}

/// <summary>Conexión cifrada a la nube. Se activa con NEGOCIOPLUS_PRUEBAS_NUBE = archivo de conexión de un negocio de prueba.</summary>
public class NubeTests
{
    private static ConfiguracionConexion Conf()
    {
        var ruta = Environment.GetEnvironmentVariable("NEGOCIOPLUS_PRUEBAS_NUBE");
        Skip.If(string.IsNullOrEmpty(ruta), "Defina NEGOCIOPLUS_PRUEBAS_NUBE.");
        Environment.SetEnvironmentVariable("NEGOCIOPLUS_CONFIG_DIR", Path.Combine(Path.GetTempPath(), "NegocioPlusPruebas"));
        return ConfiguracionConexion.DesdeJson(File.ReadAllText(ruta!));
    }

    private static void Abrir(ConfiguracionConexion c)
    {
        using var conn = new NpgsqlConnection(c.CadenaConexion());
        conn.Open();
        using var cmd = new NpgsqlCommand("SELECT ssl FROM pg_stat_ssl WHERE pid = pg_backend_pid()", conn);
        Assert.Equal(true, cmd.ExecuteScalar());
    }

    [SkippableFact]
    public void Conecta_cifrado_y_verificando_el_certificado() => Abrir(Conf());

    [SkippableFact]
    public void Rechaza_un_servidor_con_otro_nombre_u_otro_certificado()
    {
        var c = Conf();
        c.Servidor = "127.0.0.1";       // el certificado de prueba es para "localhost"
        Assert.ThrowsAny<NpgsqlException>(() => Abrir(c));
        c = Conf();
        using var clave = System.Security.Cryptography.RSA.Create(2048);
        using var otra = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=Impostor", clave, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
        c.CertificadoCa = otra.ExportCertificatePem();
        Assert.ThrowsAny<NpgsqlException>(() => Abrir(c));
    }
}

/// <summary>Abre cada pantalla con cada rol. Con NEGOCIOPLUS_CAPTURAS guarda una imagen de cada una.</summary>
public class PantallasTests(BaseDePruebas bd) : IClassFixture<BaseDePruebas>
{
    private static readonly string? Carpeta = Environment.GetEnvironmentVariable("NEGOCIOPLUS_CAPTURAS");

    private static void EnSta(Action a)
    {
        Exception? error = null;
        var t = new Thread(() => { try { Formato.Configurar(); Application.EnableVisualStyles(); a(); } catch (Exception e) { error = e; } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error is not null) throw new Exception("Falló la pantalla: " + error.Message, error);
    }

    private static void Capturar(Form f, string nombre)
    {
        Application.DoEvents();
        if (Carpeta is null) return;
        Directory.CreateDirectory(Carpeta);
        using var b = new Bitmap(f.Width, f.Height);
        f.DrawToBitmap(b, new Rectangle(Point.Empty, f.Size));
        b.Save(Path.Combine(Carpeta, nombre + ".png"), ImageFormat.Png);
    }

    private static void Mostrar(Form f, string nombre)
    {
        using (f)
        {
            f.StartPosition = FormStartPosition.Manual;
            f.Show();
            f.Location = new Point(-4000, 0);
            Capturar(f, nombre);
        }
    }

    [SkippableFact]
    public void Cada_rol_abre_todos_sus_modulos_sin_errores()
    {
        bd.Como(BaseDePruebas.Admin);
        PrepararDemo();
        var mensajes = new List<string>();
        Ui.Mostrar = (t, _) => mensajes.Add(t);
        Ui.Preguntar = _ => false;
        foreach (var rol in BaseDePruebas.Roles.Append(BaseDePruebas.Admin))
        {
            bd.Como(rol);
            EnSta(() =>
            {
                using var m = new MainForm { WindowState = FormWindowState.Normal, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, 0) };
                m.Show();
                var i = 0;
                foreach (var x in MainForm.Modulos.Where(x => x.Permisos.Length == 0 || Sesion.Puede(x.Permisos)))
                {
                    m.Abrir(x.Nombre);
                    if (rol is BaseDePruebas.Admin || x.Nombre == "Inicio") Capturar(m, $"{rol}_{i++:D2}_{x.Nombre}");
                    Application.DoEvents();
                }
            });
            Assert.True(mensajes.Count == 0, $"{rol}: {string.Join(" | ", mensajes)}");
        }
    }

    [SkippableFact]
    public void Dialogos_y_acceso()
    {
        bd.Como(BaseDePruebas.Admin);
        PrepararDemo();
        EnSta(() =>
        {
            Mostrar(new LoginForm(), "d_login");
            Mostrar(new ConexionForm("No hay conexión con el servidor de datos."), "d_conexion");
            Mostrar(new ConfiguracionInicialForm(), "d_inicial");
            Mostrar(new CambiarClaveForm(true), "d_clave");
            Mostrar(InventarioVista.Dialogo(InventarioDAO.Listar()[0]), "d_producto");
            Mostrar(new CategoriasForm(), "d_categorias");
            Mostrar(new LectorCodigoForm(), "d_lector");
            Mostrar(new NuevoPedidoForm(), "d_pedido");
            Mostrar(new ProveedoresForm(), "d_proveedores");
            Mostrar(CostosVista.Dialogo(new Gasto()), "d_costo");
            Mostrar(EmpleadosVista.Dialogo(new Empleado()), "d_empleado");
            Mostrar(PlanillaVista.Dialogo(new LineaPlanilla { Empleado = "Carla Rivas", SalarioMensual = 20000, Dias = 15 }, "quincenal", 2), "d_planilla");
            Mostrar(UsuariosVista.DialogoUsuario(new Usuario()), "d_usuario");
            Mostrar(UsuariosVista.DialogoRol(UsuariosDAO.Roles().First(r => r.Nombre == "Cajero")), "d_rol");
        });
    }

    [SkippableFact]
    public void Vender_desde_la_pantalla()
    {
        bd.Como(BaseDePruebas.Admin);
        var p = bd.Producto("Venta UI", 2);
        var preguntas = new List<string>();
        Ui.Mostrar = (_, _) => { };
        Ui.Preguntar = t => { preguntas.Add(t); return t.StartsWith("¿Registrar"); };
        EnSta(() =>
        {
            using var f = new Form();
            var v = new VentasVista();
            f.Controls.Add(v);
            f.CreateControl();
            v.Cargar();
            v.Agregar(p); v.Agregar(p); v.Agregar(p);        // la tercera supera el stock y se rechaza
            Assert.Equal(230m, VentasDAO.Obtener(v.Vender("contado")!.Value).Total);
        });
        Assert.Equal(0, InventarioDAO.PorCodigo(p.Codigo!)!.Stock);
    }

    [SkippableFact]
    public void La_marca_se_actualiza_en_vistas_y_documentos()
    {
        bd.Como(BaseDePruebas.Admin);
        PrepararDemo();
        var n = NegocioDAO.Obtener();
        using (var logo = new Bitmap(1600, 800))
        {
            using (var g = Graphics.FromImage(logo)) { g.Clear(Color.DarkOrange); g.FillEllipse(Brushes.White, 500, 100, 600, 600); }
            var ruta = Path.Combine(Path.GetTempPath(), $"logo_{bd.Sufijo}.png");
            logo.Save(ruta);
            n.Logo = Recursos.NormalizarLogo(ruta);
            File.Delete(ruta);
        }
        Assert.Equal((600, 300), Recursos.Dimensiones(n.Logo));
        (n.Nombre, n.Eslogan, n.Ruc, n.PieFactura) = ("Tienda Nueva " + bd.Sufijo, "Todo para su hogar", "J0310000000001", "Gracias por preferirnos");
        var original = NegocioDAO.Obtener();
        EnSta(() =>
        {
            using var m = new MainForm { WindowState = FormWindowState.Normal, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, 0) };
            m.Show();
            NegocioDAO.Guardar(n);
            Marca.Recargar();
            Assert.StartsWith(n.Nombre, m.Text);
            Capturar(m, "marca_nueva");
        });
        var facturas = VentasDAO.Historial(DateTime.Today.AddYears(-1), DateTime.Today, "", false);
        var id = (int)facturas.Rows[0]["id"];
        var pdf = Documentos.Factura(id);
        Guardar("factura_marca", pdf);
        var info = PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(pdf), PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import).Info;
        Assert.Equal(n.Nombre, info.Author);
        NegocioDAO.Guardar(original);
        Marca.Recargar();
        Guardar("factura", Documentos.Factura(id));
        Guardar("proforma", Documentos.Proforma((int)ProformasDAO.Listar().Rows[0]["id"]));
        Guardar("pedido", Documentos.Pedido((int)PedidosDAO.Listar().Rows[0]["id"]));
        if (PlanillaDAO.Listar().Rows is { Count: > 0 } pl)
        {
            Guardar("planilla", Documentos.Planilla((int)pl[0]["id"]));
            Guardar("colillas", Documentos.Colillas((int)pl[0]["id"]));
        }
    }

    private static void Guardar(string nombre, byte[] pdf)
    {
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        if (Carpeta is null) return;
        Directory.CreateDirectory(Carpeta);
        File.WriteAllBytes(Path.Combine(Carpeta, nombre + ".pdf"), pdf);
    }

    private void PrepararDemo()
    {
        if (PedidosDAO.Listar().Rows.Count > 0 && ProformasDAO.Listar().Rows.Count > 0) return;
        var a = bd.Producto("Taladro percutor 1/2\"", 25, 1200, 1850);
        var b = bd.Producto("Pintura blanca galón", 6, 380, 560, 15, 5);
        VentasDAO.Registrar("Ferretera del Norte", "8765-4321", "Estelí", "credito", [(a.Id, 2), (b.Id, 1)]);
        VentasDAO.Registrar("", "", "", "contado", [(b.Id, 3)]);
        ProformasDAO.Registrar("José Pérez", "8888-1111", "Managua", [(a.Id, 1)]);
        PedidosDAO.GuardarProveedor(new Proveedor { Nombre = "Distribuidora Central", Telefono = "2222-3333" });
        PedidosDAO.Crear(PedidosDAO.Proveedores()[0].Id, [new(b.Id, 24, 380, 560)]);
    }
}
