using System.Text.Json;
using GyG.Datos;
using GyG.Negocio;
using GyG.Utils;

namespace GyG.Presentacion;

/// <summary>Conexión al servidor: local (Docker) o nube de CodeTree.</summary>
public sealed class ConexionForm : DialogoEdicion
{
    public ConexionForm(string? problema = null) : base("Negocio+ - Conexión al servidor de datos", "Probar y guardar", 560)
    {
        ShowInTaskbar = true;
        var c = ConfiguracionConexion.Cargar() ?? new();
        if (problema is not null) Nota(problema, Color.FromArgb(0x8A, 0x5A, 0x00));
        Nota("Importe el archivo de conexión: conexion-local.json (lo crea instalar.ps1) o el archivo que le entregó CodeTree para la nube. También puede escribir los datos.");
        var modo = Campo("Tipo de servidor", Ui.Combo(["Local (este negocio)", "Nube de CodeTree"], x => x.StartsWith('L') == (c.Modo == "local")));
        var servidor = Campo("Servidor", Ui.Texto(c.Servidor));
        var puerto = Campo("Puerto", Ui.Numero(c.Puerto, 0, 65535, 1));
        puerto.ThousandsSeparator = false;
        var bd = Campo("Base de datos", Ui.Texto(c.Base));
        var usuario = Campo("Usuario", Ui.Texto(c.Usuario));
        var clave = Campo("Contraseña", Ui.Clave());
        clave.MaxLength = 200;
        clave.Text = c.Clave;
        var ca = c.CertificadoCa;
        var estadoCa = Campo("Certificado", Ui.Etiqueta(ca is null ? "Sin certificado (solo se usa en la nube)" : "Certificado cargado"));

        Botones.Controls.Add(Ui.Boton("Importar archivo...", Estilo.Primario, () =>
        {
            using var d = new OpenFileDialog { Filter = "Archivo de conexión (*.json)|*.json" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            Ui.Intentar(() =>
            {
                ConfiguracionConexion n;
                try { n = ConfiguracionConexion.DesdeJson(File.ReadAllText(d.FileName)); }
                catch (JsonException) { throw new InvalidDataException("El archivo no es una conexión de Negocio+."); }
                modo.SelectedIndex = n.Modo == "local" ? 0 : 1;
                (servidor.Text, puerto.Value, bd.Text, usuario.Text, clave.Text, ca) = (n.Servidor, n.Puerto, n.Base, n.Usuario, n.Clave, n.CertificadoCa);
                estadoCa.Text = ca is null ? "Sin certificado (solo se usa en la nube)" : "Certificado cargado";
            });
        }));

        Guardar = () =>
        {
            var n = new ConfiguracionConexion
            {
                Modo = modo.SelectedIndex == 0 ? "local" : "nube", Servidor = servidor.Text.Trim(), Puerto = (int)puerto.Value,
                Base = bd.Text.Trim(), Usuario = usuario.Text.Trim(), Clave = clave.Text, CertificadoCa = ca
            };
            n.Validar();
            var anterior = Conexion.Actual;
            try
            {
                Conexion.Configurar(n);
                Conexion.Verificar();
            }
            catch
            {
                if (anterior is not null) Conexion.Configurar(anterior);
                throw;
            }
            n.Guardar();
        };
    }
}

/// <summary>Primer arranque: nombre del negocio y primer administrador.</summary>
public sealed class ConfiguracionInicialForm : DialogoEdicion
{
    public ConfiguracionInicialForm() : base("Bienvenido a Negocio+", "Comenzar", 500)
    {
        ShowInTaskbar = true;
        Nota("Configure su negocio. Después podrá cambiar el logo, los datos de factura y más en \"Mi negocio\".");
        var negocio = Campo("Nombre del negocio", Ui.Texto(maximo: 100));
        var nombre = Campo("Su nombre completo", Ui.Texto(maximo: 100));
        var usuario = Campo("Usuario administrador", Ui.Texto("admin", 50));
        var clave = Campo("Contraseña", Ui.Clave("Mínimo 8 caracteres"));
        var repetir = Campo("Repita la contraseña", Ui.Clave());
        Guardar = () =>
        {
            if (Formato.Nulo(negocio.Text) is null || Formato.Nulo(nombre.Text) is null || Formato.Nulo(usuario.Text) is null)
                throw new InvalidOperationException("Complete todos los campos.");
            if (clave.Text != repetir.Text) throw new InvalidOperationException("Las contraseñas no coinciden.");
            UsuariosDAO.ConfiguracionInicial(negocio.Text, usuario.Text, nombre.Text, clave.Text);
            Marca.Recargar();
        };
    }
}

public sealed class CambiarClaveForm : DialogoEdicion
{
    public CambiarClaveForm(bool obligatorio = false) : base("Cambiar contraseña")
    {
        if (obligatorio) Nota("Su contraseña es temporal. Elija una nueva para continuar.");
        var actual = Campo("Contraseña actual", Ui.Clave());
        var nueva = Campo("Nueva contraseña", Ui.Clave("Mínimo 8 caracteres"));
        var repetir = Campo("Repita la nueva", Ui.Clave());
        Guardar = () =>
        {
            if (nueva.Text != repetir.Text) throw new InvalidOperationException("Las contraseñas no coinciden.");
            UsuariosDAO.CambiarMiClave(actual.Text, nueva.Text);
            Sesion.DebeCambiarClave = false;
        };
    }
}

public sealed class LoginForm : Form
{
    private readonly TextBox _usuario = Ui.Texto(maximo: 50), _clave = Ui.Clave();

    public LoginForm()
    {
        Ui.Preparar(this, $"{Marca.Datos.Nombre} - Iniciar sesión", 760, 440);
        Padding = Padding.Empty;
        BackColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterScreen;

        var izquierda = new Panel { Dock = DockStyle.Left, Width = Ui.Px(330), BackColor = Tema.Azul, Padding = new Padding(Ui.Px(30)) };
        izquierda.Controls.Add(new PictureBox { Image = Recursos.Imagen(Recursos.Bytes("logo_claro.png")), SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill });
        izquierda.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = Ui.Px(4), BackColor = Tema.Amarillo });
        Controls.Add(izquierda);

        int x = Ui.Px(375), ancho = Ui.Px(340);
        void Poner(Control c, int y, int alto) { c.SetBounds(x, Ui.Px(y), ancho, Ui.Px(alto)); Controls.Add(c); }
        Poner(new PictureBox { Image = Recursos.Imagen(Marca.Datos.Logo ?? Recursos.Bytes("icono.png")), SizeMode = PictureBoxSizeMode.Zoom }, 26, 84);
        Poner(new Label { Text = Marca.Datos.Nombre, Font = Tema.Fuente(15f, FontStyle.Bold), ForeColor = Tema.Azul, TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true, UseMnemonic = false }, 114, 34);
        Poner(new Label { Text = Marca.Datos.Eslogan, ForeColor = Tema.TextoSuave, Font = Tema.Fuente(9f), TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true, UseMnemonic = false }, 148, 22);
        Poner(new Label { Text = "Usuario" }, 180, 22);
        Poner(_usuario, 203, 28);
        Poner(new Label { Text = "Contraseña" }, 243, 22);
        Poner(_clave, 266, 28);
        var entrar = Ui.Boton("Iniciar sesión", Estilo.Guardar, Entrar);
        entrar.AutoSize = false;
        Poner(entrar, 318, 42);
        var enlace = new LinkLabel { Text = "Cambiar conexión al servidor", LinkColor = Tema.Azul, TextAlign = ContentAlignment.MiddleCenter, Font = Tema.Fuente(9f) };
        enlace.LinkClicked += (_, _) => DialogResult = DialogResult.Retry;
        Poner(enlace, 378, 24);
        AcceptButton = entrar;
        Shown += (_, _) => _usuario.Focus();
    }

    private void Entrar()
    {
        if (Ui.Intentar(() => Sesion.Iniciar(_usuario.Text, _clave.Text)))
        {
            DialogResult = DialogResult.OK;
            return;
        }
        _clave.Clear();
        _clave.Focus();
    }
}
