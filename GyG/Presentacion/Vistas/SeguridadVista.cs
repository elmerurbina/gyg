using System.Data;
using System.Text.Json;
using GyG.Datos;
using GyG.Entidades;
using GyG.Negocio;
using GyG.Utils;

namespace GyG.Presentacion.Vistas;

/// <summary>Usuarios, roles y permisos (RBAC).</summary>
public sealed class UsuariosVista : Vista
{
    private readonly Grilla _usuarios = new(("username", "Usuario", 18, ""), ("nombre_completo", "Nombre", 28, ""), ("rol", "Rol", 16, ""), ("activo", "Activo", 9, ""), ("bloqueado", "Bloqueado", 11, ""), ("ultimo_acceso", "Último acceso", 19, "dd/MM/yyyy HH:mm"));
    private readonly Grilla _roles = new(("Nombre", "Rol", 25, ""), ("Descripcion", "Descripción", 60, ""), ("EsSistema", "Del sistema", 15, ""));

    public UsuariosVista()
    {
        var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(Ui.Px(14), Ui.Px(5)) };
        var u = new TabPage("Usuarios") { BackColor = Tema.Fondo, Padding = new Padding(Ui.Px(10)) };
        Ui.Apilar(u, Ui.Fila(Ui.Boton("Nuevo usuario", Estilo.Guardar, () => EditarUsuario(true)), Ui.Boton("Editar / restablecer contraseña", Estilo.Primario, () => EditarUsuario(false))), _usuarios);
        var r = new TabPage("Roles y permisos") { BackColor = Tema.Fondo, Padding = new Padding(Ui.Px(10)) };
        Ui.Apilar(r, Ui.Fila(Ui.Boton("Nuevo rol", Estilo.Guardar, () => EditarRol(new Rol())), Ui.Boton("Editar permisos", Estilo.Primario, EditarRolActual), Ui.Boton("Eliminar", Estilo.Eliminar, EliminarRol)), _roles);
        _usuarios.AlDobleClic(() => EditarUsuario(false));
        _roles.AlDobleClic(EditarRolActual);
        tabs.TabPages.Add(u);
        tabs.TabPages.Add(r);
        Controls.Add(tabs);
    }

    public override void Cargar()
    {
        _usuarios.Enlazar(UsuariosDAO.Listar());
        _roles.Enlazar(UsuariosDAO.Roles());
    }

    private void EditarUsuario(bool nuevo)
    {
        if (!nuevo && Seleccionado(_usuarios) is null) return;
        var x = nuevo ? new Usuario() : new Usuario
        {
            Id = _usuarios.IdActual!.Value, Username = $"{_usuarios.Valor("username")}", NombreCompleto = $"{_usuarios.Valor("nombre_completo")}",
            IdRol = (int)_usuarios.Valor("id_rol")!, Activo = (bool)_usuarios.Valor("activo")!
        };
        DialogoEdicion? d = null;
        if (Ui.Intentar(() => d = DialogoUsuario(x)) && d!.Mostrar(this)) Recargar();
    }

    internal static DialogoEdicion DialogoUsuario(Usuario x)
    {
        var d = new DialogoEdicion(x.Id == 0 ? "Nuevo usuario" : "Editar usuario");
        var user = d.Campo("Usuario *", Ui.Texto(x.Username, 50));
        var nombre = d.Campo("Nombre completo *", Ui.Texto(x.NombreCompleto, 100));
        var rol = d.Campo("Rol *", Ui.Combo(UsuariosDAO.Roles(), r => r.Id == x.IdRol));
        var clave = d.Campo(x.Id == 0 ? "Contraseña temporal *" : "Nueva contraseña", Ui.Clave(x.Id == 0 ? "Mínimo 8 caracteres" : "Vacío = no cambiar"));
        var activo = d.Campo("", Ui.Casilla("Puede iniciar sesión", x.Activo));
        d.Nota("Con una contraseña nueva, la persona deberá cambiarla al entrar.");
        d.Guardar = () =>
        {
            if (Formato.Nulo(user.Text) is null || Formato.Nulo(nombre.Text) is null) throw new InvalidOperationException("Escriba el usuario y el nombre.");
            if (rol.SelectedItem is not Rol r) throw new InvalidOperationException("Elija un rol.");
            UsuariosDAO.Guardar(new Usuario { Id = x.Id, Username = user.Text.Trim(), NombreCompleto = nombre.Text.Trim(), IdRol = r.Id, Activo = activo.Checked }, clave.Text == "" ? null : clave.Text);
        };
        return d;
    }

    private void EditarRolActual()
    {
        if (_roles.Actual<Rol>() is { } r) EditarRol(r);
    }

    private void EditarRol(Rol r)
    {
        if (r.EsSistema) { Ui.Info("El rol Administrador siempre tiene todos los permisos y no se modifica."); return; }
        DialogoEdicion? d = null;
        if (Ui.Intentar(() => d = DialogoRol(r)) && d!.Mostrar(this)) Recargar();
    }

    internal static DialogoEdicion DialogoRol(Rol r)
    {
        var d = new DialogoEdicion(r.Id == 0 ? "Nuevo rol" : "Editar rol", ancho: 620);
        var nombre = d.Campo("Nombre *", Ui.Texto(r.Nombre, 60));
        var desc = d.Campo("Descripción", Ui.Texto(r.Descripcion, 200));
        var lista = d.Campo("Permisos", new CheckedListBox { CheckOnClick = true, Height = Ui.Px(420), IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle });
        var tiene = r.Id == 0 ? [] : UsuariosDAO.PermisosDeRol(r.Id);
        foreach (var p in UsuariosDAO.Permisos()) lista.Items.Add(p, tiene.Contains(p.Codigo));
        d.Guardar = () => UsuariosDAO.GuardarRol(r.Id == 0 ? null : r.Id, Formato.Nulo(nombre.Text) ?? throw new InvalidOperationException("Escriba el nombre del rol."), Formato.Nulo(desc.Text),
            [.. lista.CheckedItems.Cast<PermisoInfo>().Select(p => p.Codigo)]);
        return d;
    }

    private void EliminarRol()
    {
        if (_roles.Actual<Rol>() is { } r && Ui.Preguntar($"¿Eliminar el rol \"{r.Nombre}\"?") && Ui.Intentar(() => UsuariosDAO.EliminarRol(r.Id))) Recargar();
    }
}

/// <summary>Bitácora de solo lectura: quién hizo qué, cuándo y qué cambió.</summary>
public sealed class AuditoriaVista : Vista
{
    private const string Todos = "(todos)";
    private readonly Grilla _g = new(("fecha", "Fecha", 17, "dd/MM/yyyy HH:mm:ss"), ("usuario", "Usuario", 13, ""), ("accion", "Acción", 13, ""), ("tabla", "Módulo", 14, ""), ("registro_id", "Registro", 9, ""), ("despues", "Datos", 40, ""));
    private readonly Grilla _cambios = new(("campo", "Campo", 22, ""), ("antes", "Antes", 39, ""), ("despues", "Después", 39, ""));
    private readonly DateTimePicker _desde, _hasta;
    private readonly ComboBox _usuario = Ui.Combo([Todos], ancho: 140);
    private readonly ComboBox _accion = Ui.Combo([Todos], ancho: 150), _tabla = Ui.Combo([Todos], ancho: 150);

    public AuditoriaVista()
    {
        (_desde, _hasta) = Rango(Recargar);
        foreach (var c in new[] { _usuario, _accion, _tabla }) c.SelectedIndexChanged += (_, _) => Recargar();
        _g.SelectionChanged += (_, _) => MostrarCambios();
        var abajo = new Panel { Height = Ui.Px(200), Dock = DockStyle.Bottom, Padding = new Padding(0, Ui.Px(10), 0, 0) };
        abajo.Controls.Add(_cambios);
        Ui.Apilar(this, Barra(Ui.Etiqueta("Desde"), _desde, Ui.Etiqueta("Hasta"), _hasta, Ui.Etiqueta("Usuario"), _usuario, Ui.Etiqueta("Acción"), _accion, Ui.Etiqueta("Módulo"), _tabla,
            Ui.Boton("Exportar", Estilo.Neutro, () => Ui.ExportarCsv(_g, "auditoria"))), _g);
        Controls.Add(abajo);
        abajo.SendToBack();     // se acopla antes que la lista
    }

    private static string? Filtro(ComboBox c) => c.SelectedIndex <= 0 ? null : c.Text;

    public override void Cargar()
    {
        if (_usuario.Items.Count == 1)
        {
            _usuario.Items.AddRange([.. AuditoriaDAO.Valores("usuario")]);
            _accion.Items.AddRange([.. AuditoriaDAO.Valores("accion")]);
            _tabla.Items.AddRange([.. AuditoriaDAO.Valores("tabla")]);
        }
        _g.Enlazar(AuditoriaDAO.Buscar(_desde.Value, _hasta.Value, Filtro(_usuario), Filtro(_tabla), Filtro(_accion)));
        MostrarCambios();
    }

    private void MostrarCambios()
    {
        var t = new DataTable();
        foreach (var c in new[] { "campo", "antes", "despues" }) t.Columns.Add(c);
        var (a, d) = (Leer("antes"), Leer("despues"));
        foreach (var k in a.Keys.Union(d.Keys)) t.Rows.Add(k, a.GetValueOrDefault(k), d.GetValueOrDefault(k));
        _cambios.DataSource = t;
    }

    private Dictionary<string, string> Leer(string campo)
    {
        if (_g.Valor(campo) is not string s) return [];
        using var j = JsonDocument.Parse(s);
        return j.RootElement.ValueKind == JsonValueKind.Object ? j.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.ToString()) : [];
    }
}
