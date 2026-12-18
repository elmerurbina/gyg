using GyG.Datos;
using GyG.Negocio;
using GyG.Presentacion;
using GyG.Utils;

namespace GyG;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Formato.Configurar();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Ui.Aviso(Ui.MensajeDe(e.Exception));
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception x) Ui.Registrar(x); };

        while (Conectar() && Configurar())
        {
            using (var login = new LoginForm())
            {
                var r = login.ShowDialog();
                if (r == DialogResult.Retry)            // pidió cambiar la conexión
                {
                    new ConexionForm().Mostrar(null);
                    continue;
                }
                if (r != DialogResult.OK) return;
            }
            if (Sesion.DebeCambiarClave && !new CambiarClaveForm(obligatorio: true).Mostrar(null))
            {
                Sesion.Cerrar();
                continue;
            }
            using var principal = new MainForm();
            Application.Run(principal);
            Sesion.Cerrar();
            if (!principal.VolverAlLogin) return;
        }
    }

    /// <summary>Se asegura de tener un servidor al que conectarse; si no, abre la pantalla de conexión.</summary>
    private static bool Conectar()
    {
        string? problema = null;
        while (true)
        {
            if (ConfiguracionConexion.Cargar() is { } c)
            {
                try
                {
                    Conexion.Configurar(c);
                    Conexion.Verificar();
                    return true;
                }
                catch (Exception e) { problema = Ui.MensajeDe(e); }
            }
            if (!new ConexionForm(problema).Mostrar(null)) return false;
        }
    }

    private static bool Configurar()
    {
        var listo = false;
        if (!Ui.Intentar(() => { Marca.Recargar(); listo = !UsuariosDAO.RequiereConfiguracion(); })) return false;
        return listo || new ConfiguracionInicialForm().Mostrar(null);
    }
}
