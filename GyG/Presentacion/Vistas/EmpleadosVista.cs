using GyG.Datos;
using GyG.Entidades;
using GyG.Negocio;
using GyG.Utils;

namespace GyG.Presentacion.Vistas;

public sealed class EmpleadosVista : Vista
{
    private readonly Grilla _g = new(("Nombre", "Empleado", 22, ""), ("Cargo", "Cargo", 14, ""), ("Cedula", "Cédula", 14, ""), ("NumeroInss", "N° INSS", 10, ""), ("Telefono", "Teléfono", 11, ""),
        ("SalarioMensual", "Salario mensual", 14, "C2"), ("FechaIngreso", "Ingreso", 10, "dd/MM/yyyy"), ("FechaSalida", "Salida", 10, "dd/MM/yyyy"), ("Activo", "Activo", 7, ""));
    private readonly CheckBox _inactivos = Ui.Casilla("Mostrar inactivos", false);
    private readonly FlowLayoutPanel _kpi = Ui.Fila();

    public EmpleadosVista()
    {
        var g = Sesion.Puede(Permisos.EmpleadosGestionar);
        _inactivos.CheckedChanged += (_, _) => Recargar();
        if (g) _g.AlDobleClic(Editar);
        Ui.Apilar(this, _kpi, Barra(Si(g, Ui.Boton("Nuevo empleado", Estilo.Guardar, () => AbrirDialogo(new Empleado()))), Si(g, Ui.Boton("Editar", Estilo.Primario, Editar)),
            Si(g, Ui.Boton("Dar de baja", Estilo.Eliminar, Baja)), Si(g, Ui.Boton("Reactivar", Estilo.Neutro, Reactivar)),
            Ui.Boton("Exportar", Estilo.Neutro, () => Ui.ExportarCsv(_g, "empleados")), _inactivos), _g);
    }

    public override void Cargar()
    {
        var l = EmpleadosDAO.Listar(!_inactivos.Checked);
        var activos = l.Where(e => e.Activo).ToList();
        Ui.Tarjetas(_kpi, Ui.Tarjeta("Empleados activos", $"{activos.Count}", Tema.Azul), Ui.Tarjeta("Salarios por mes", $"{activos.Sum(e => e.SalarioMensual):C2}", Tema.Verde, "Sin cargas patronales"));
        _g.Enlazar(l);
    }

    private Empleado? Actual()
    {
        if (_g.Actual<Empleado>() is { } e) return e;
        Ui.Info("Seleccione primero un empleado.");
        return null;
    }

    private void Editar()
    {
        if (Actual() is { } e) AbrirDialogo(e);
    }

    private void AbrirDialogo(Empleado e)
    {
        if (Dialogo(e).Mostrar(this)) Recargar();
    }

    private void Baja()
    {
        if (Actual() is not { } e) return;
        if (!e.Activo) { Ui.Info("Ya está dado de baja."); return; }
        var d = new DialogoEdicion("Dar de baja", "Dar de baja");
        d.Nota($"{e.Nombre} dejará de aparecer en las próximas planillas. Su historial se conserva.");
        var f = d.Campo("Último día de trabajo", Ui.Fecha(DateTime.Today));
        d.Guardar = () => EmpleadosDAO.DarDeBaja(e.Id, f.Value.Date >= e.FechaIngreso.Date ? f.Value : throw new InvalidOperationException("La salida no puede ser anterior al ingreso."));
        if (d.Mostrar(this)) Recargar();
    }

    private void Reactivar()
    {
        if (Actual() is not { } e) return;
        if (e.Activo) { Ui.Info("El empleado ya está activo."); return; }
        if (Ui.Preguntar($"¿Reactivar a {e.Nombre}?") && Ui.Intentar(() => EmpleadosDAO.Reactivar(e.Id))) Recargar();
    }

    internal static DialogoEdicion Dialogo(Empleado e)
    {
        var d = new DialogoEdicion(e.Id == 0 ? "Nuevo empleado" : "Editar empleado");
        var nombre = d.Campo("Nombre completo *", Ui.Texto(e.Nombre, 150));
        var cedula = d.Campo("Cédula", Ui.Texto(e.Cedula, 30));
        var inss = d.Campo("N° INSS", Ui.Texto(e.NumeroInss, 30));
        var cargo = d.Campo("Cargo", Ui.Texto(e.Cargo, 80));
        var salario = d.Campo("Salario mensual *", Ui.Numero(e.SalarioMensual));
        var ingreso = d.Campo("Fecha de ingreso", Ui.Fecha(e.FechaIngreso));
        var tel = d.Campo("Teléfono", Ui.Texto(e.Telefono, 30));
        var email = d.Campo("Correo", Ui.Texto(e.Email, 120));
        var dir = d.Campo("Dirección", Ui.Texto(e.Direccion, 250));
        var cuenta = d.Campo("Cuenta bancaria", Ui.Texto(e.CuentaBancaria, 60));
        d.Guardar = () => EmpleadosDAO.Guardar(new Empleado
        {
            Id = e.Id, Nombre = Formato.Nulo(nombre.Text) ?? throw new InvalidOperationException("Escriba el nombre."), Cedula = Formato.Nulo(cedula.Text), NumeroInss = Formato.Nulo(inss.Text),
            Cargo = Formato.Nulo(cargo.Text), SalarioMensual = salario.Value > 0 ? salario.Value : throw new InvalidOperationException("El salario debe ser mayor que 0."),
            FechaIngreso = ingreso.Value.Date, Telefono = Formato.Nulo(tel.Text), Email = Formato.Nulo(email.Text), Direccion = Formato.Nulo(dir.Text), CuentaBancaria = Formato.Nulo(cuenta.Text)
        });
        return d;
    }
}
