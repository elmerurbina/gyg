using GyG.Datos;
using GyG.Entidades;

namespace GyG.Negocio;

/// <summary>Códigos de permiso; deben coincidir con la tabla "permiso".</summary>
public static class Permisos
{
    public const string InventarioVer = "inventario.ver", InventarioEditar = "inventario.editar",
        VentasVer = "ventas.ver", VentasCrear = "ventas.crear", VentasCreditos = "ventas.creditos",
        Proformas = "proformas.gestionar", PedidosVer = "pedidos.ver", PedidosGestionar = "pedidos.gestionar",
        ClientesVer = "clientes.ver", ClientesEditar = "clientes.editar", CostosVer = "costos.ver", CostosGestionar = "costos.gestionar",
        EmpleadosVer = "empleados.ver", EmpleadosGestionar = "empleados.gestionar",
        PlanillaVer = "planilla.ver", PlanillaGestionar = "planilla.gestionar", PlanillaAprobar = "planilla.aprobar",
        Contabilidad = "contabilidad.ver", Graficos = "graficos.ver", Usuarios = "usuarios.gestionar",
        Auditoria = "auditoria.ver", Configuracion = "configuracion.editar";
}

/// <summary>
/// Usuario que inició sesión. Aquí los permisos solo deciden qué se muestra;
/// quien realmente autoriza cada operación es la base de datos a partir del token.
/// </summary>
public static class Sesion
{
    private static HashSet<string> _permisos = [];

    public static string? Token { get; private set; }
    public static int IdUsuario { get; private set; }
    public static string Usuario { get; private set; } = "";
    public static string Nombre { get; private set; } = "";
    public static string Rol { get; private set; } = "";
    public static bool DebeCambiarClave { get; set; }

    public static bool Puede(params string[] permisos) => permisos.Any(_permisos.Contains);

    public static void Iniciar(string usuario, string clave)
    {
        Olvidar();
        var r = UsuariosDAO.Login(usuario, clave);
        switch (r.Estado)
        {
            case "ok": break;
            case "bloqueado": throw new InvalidOperationException("Demasiados intentos fallidos. Espere 15 minutos o pida a un administrador que restablezca su contraseña.");
            default: throw new InvalidOperationException("Usuario o contraseña incorrectos.");
        }
        Token = r.Token;
        (IdUsuario, Usuario, Nombre, Rol, DebeCambiarClave) = (r.Id, r.Username!, r.NombreCompleto!, r.Rol!, r.DebeCambiarClave);
        _permisos = [.. r.Permisos ?? []];
    }

    public static void Cerrar()
    {
        if (Token is null) return;
        try { UsuariosDAO.CerrarSesion(); }
        catch (Exception e) when (e is Npgsql.NpgsqlException or TimeoutException) { /* sin conexión: la sesión expira sola */ }
        Olvidar();
    }

    private static void Olvidar()
    {
        Token = null;
        _permisos = [];
        (IdUsuario, Usuario, Nombre, Rol, DebeCambiarClave) = (0, "", "", "", false);
    }
}

/// <summary>Identidad del negocio. Al cambiarla, todas las vistas se actualizan; los PDF la leen al generarse.</summary>
public static class Marca
{
    public static DatosNegocio Datos { get; private set; } = new();
    public static event Action? Cambiada;

    public static void Recargar()
    {
        Datos = NegocioDAO.Obtener();
        Cambiada?.Invoke();
    }
}
