using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GyG.Negocio;
using Npgsql;

namespace GyG.Datos;

/// <summary>Datos para llegar al servidor: el Docker local del cliente o la nube de CodeTree.</summary>
public sealed class ConfiguracionConexion
{
    public string Modo { get; set; } = "local";          // local | nube
    public string Servidor { get; set; } = "localhost";
    public int Puerto { get; set; } = 5440;
    public string Base { get; set; } = "negocioplus";
    public string Usuario { get; set; } = "negocioplus_app";
    public string Clave { get; set; } = "";
    public string? CertificadoCa { get; set; }           // PEM; obligatorio en la nube

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static string Carpeta => Environment.GetEnvironmentVariable("NEGOCIOPLUS_CONFIG_DIR")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NegocioPlus");
    private static string Archivo => Path.Combine(Carpeta, "conexion.dat");

    public static ConfiguracionConexion DesdeJson(string json)
    {
        var c = JsonSerializer.Deserialize<ConfiguracionConexion>(json, Json) ?? throw new InvalidDataException("Archivo de conexión vacío.");
        c.Validar();
        return c;
    }

    public void Validar()
    {
        if (Modo is not ("local" or "nube")) throw new InvalidDataException("El modo debe ser local o nube.");
        if (string.IsNullOrWhiteSpace(Servidor) || string.IsNullOrWhiteSpace(Base) || string.IsNullOrWhiteSpace(Usuario) || string.IsNullOrEmpty(Clave))
            throw new InvalidDataException("Complete servidor, base, usuario y contraseña.");
        if (Puerto is < 1 or > 65535) throw new InvalidDataException("El puerto no es válido.");
        if (Modo == "nube" && string.IsNullOrWhiteSpace(CertificadoCa))
            throw new InvalidDataException("La conexión a la nube requiere el certificado incluido en el archivo que entrega CodeTree.");
    }

    /// <summary>Se guarda cifrado con la cuenta de Windows del usuario (DPAPI).</summary>
    public void Guardar()
    {
        Validar();
        Directory.CreateDirectory(Carpeta);
        var datos = ProtectedData.Protect(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this, Json)), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(Archivo, datos);
    }

    public static ConfiguracionConexion? Cargar()
    {
        if (!File.Exists(Archivo)) return null;
        try
        {
            return DesdeJson(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Archivo), null, DataProtectionScope.CurrentUser)));
        }
        catch (Exception e) when (e is CryptographicException or JsonException or InvalidDataException)
        {
            return null;   // archivo dañado o de otro usuario: se vuelve a pedir la conexión
        }
    }

    public string CadenaConexion()
    {
        var b = new NpgsqlConnectionStringBuilder
        {
            Host = Servidor, Port = Puerto, Database = Base, Username = Usuario, Password = Clave,
            ApplicationName = "Negocio+", Timeout = 10, CommandTimeout = 60, MaxPoolSize = 8, ConnectionIdleLifetime = 60,
            KeepAlive = 30, SslMode = SslMode.Prefer
        };
        if (Modo == "nube")
        {
            // Se verifica el certificado y el nombre del servidor: evita conectarse a un impostor.
            Directory.CreateDirectory(Carpeta);
            var ca = Path.Combine(Carpeta, "ca-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(CertificadoCa!)))[..16] + ".crt");
            if (!File.Exists(ca)) File.WriteAllText(ca, CertificadoCa);
            b.SslMode = SslMode.VerifyFull;
            b.RootCertificate = ca;
        }
        return b.ConnectionString;
    }
}

public static class Conexion
{
    /// <summary>Última migración que esta versión de la aplicación necesita.</summary>
    public const string MigracionRequerida = "004_seguridad.sql";

    private static string? _cadena;

    public static ConfiguracionConexion? Actual { get; private set; }

    public static void Configurar(ConfiguracionConexion c)
    {
        NpgsqlConnection.ClearAllPools();
        _cadena = c.CadenaConexion();
        Actual = c;
    }

    /// <summary>Abre una conexión identificada con la sesión del usuario: la base aplica sus permisos y la auditoría.</summary>
    public static NpgsqlConnection ObtenerConexion()
    {
        var conn = new NpgsqlConnection(_cadena ?? throw new InvalidOperationException("La conexión no está configurada."));
        try
        {
            conn.Open();
            using var cmd = new NpgsqlCommand("SELECT set_config('app.token', $1, false)", conn);
            cmd.Parameters.Add(new NpgsqlParameter { Value = Sesion.Token ?? "" });
            cmd.ExecuteNonQuery();
            return conn;
        }
        catch
        {
            conn.Dispose();
            throw;
        }
    }

    /// <summary>Comprueba que el servidor responde y que tiene la versión de esquema necesaria.</summary>
    public static void Verificar()
    {
        bool lista;
        try
        {
            lista = Db.Escalar<bool>("SELECT EXISTS (SELECT 1 FROM migracion WHERE nombre = @n)", new { n = MigracionRequerida });
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UndefinedTable)
        {
            lista = false;
        }
        if (!lista) throw new InvalidOperationException("El servidor tiene una versión anterior. Ejecute de nuevo instalar.ps1 (o contacte a CodeTree si usa la nube).");
    }

    public static string Equipo => Dns.GetHostName();
}
