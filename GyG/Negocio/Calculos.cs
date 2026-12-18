using GyG.Datos;
using GyG.Entidades;

namespace GyG.Negocio;

/// <summary>Línea del carrito. Misma fórmula que fn_registrar_venta: el IVA se aplica sobre el precio ya descontado.</summary>
public sealed class ProductoCarrito
{
    public int Id { get; init; }
    public string Nombre { get; init; } = "";
    public int Stock { get; init; }
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; init; }
    public decimal IVA { get; init; }
    public decimal Descuento { get; init; }

    public decimal Base => Redondear(PrecioUnitario * Cantidad);
    public decimal MontoDescuento => Redondear(Base * Descuento / 100);
    public decimal MontoIva => Redondear((Base - MontoDescuento) * IVA / 100);
    public decimal Subtotal => Base - MontoDescuento + MontoIva;

    internal static decimal Redondear(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}

public sealed record ParametrosPlanilla(string Frecuencia, decimal InssLaboral, decimal InssPatronal, decimal Inatec, IReadOnlyList<TramoIr> Tramos)
{
    public int DiasPeriodo => Frecuencia == "mensual" ? 30 : 15;
    public int PeriodosAnuales => Frecuencia == "mensual" ? 12 : 24;
}

/// <summary>Cálculo de planilla para Nicaragua (INSS, INATEC e IR de rentas del trabajo).</summary>
public static class CalculoPlanilla
{
    private static decimal R(decimal v) => ProductoCarrito.Redondear(v);

    public static decimal IrAnual(decimal rentaNeta, IReadOnlyList<TramoIr> tramos)
    {
        var t = tramos.Where(x => rentaNeta > x.Desde).MaxBy(x => x.Desde);
        return t is null ? 0 : t.ImpuestoBase + (rentaNeta - t.Desde) * t.Porcentaje / 100;
    }

    /// <summary>Completa los montos de la línea a partir del salario, días, horas extra y ajustes.</summary>
    public static void Calcular(LineaPlanilla l, ParametrosPlanilla p)
    {
        if (l.Dias < 0 || l.Dias > p.DiasPeriodo) throw new InvalidOperationException($"Los días de {l.Empleado} deben estar entre 0 y {p.DiasPeriodo}.");
        if (l.HorasExtra < 0 || l.OtrosIngresos < 0 || l.OtrasDeducciones < 0) throw new InvalidOperationException("No se permiten valores negativos.");

        l.SalarioOrdinario = R(l.SalarioMensual / 30 * l.Dias);
        l.PagoHorasExtra = R(l.SalarioMensual / 30 / 8 * 2 * l.HorasExtra);      // hora extra al 100 % adicional
        l.TotalDevengado = l.SalarioOrdinario + l.PagoHorasExtra + l.OtrosIngresos;
        l.InssLaboral = R(l.TotalDevengado * p.InssLaboral / 100);

        // IR: se proyecta al año el salario ordinario; los pagos variables tributan como renta adicional no recurrente.
        var factor = 1 - p.InssLaboral / 100;
        var anual = l.SalarioOrdinario * factor * p.PeriodosAnuales;
        var variable = (l.PagoHorasExtra + l.OtrosIngresos) * factor;
        var irFijo = IrAnual(anual, p.Tramos);
        l.Ir = R(irFijo / p.PeriodosAnuales + IrAnual(anual + variable, p.Tramos) - irFijo);

        l.Neto = l.TotalDevengado - l.InssLaboral - l.Ir - l.OtrasDeducciones;
        if (l.Neto < 0) throw new InvalidOperationException($"Las deducciones de {l.Empleado} superan su salario del período.");

        l.InssPatronal = R(l.TotalDevengado * p.InssPatronal / 100);
        l.Inatec = R(l.TotalDevengado * p.Inatec / 100);
        l.Vacaciones = R(l.SalarioOrdinario / 12);      // provisiones: 2.5 días por mes
        l.Aguinaldo = R(l.SalarioOrdinario / 12);
    }

    public static (DateTime Inicio, DateTime Fin) Periodo(DateTime fecha, string frecuencia)
    {
        var primero = new DateTime(fecha.Year, fecha.Month, 1);
        var ultimo = primero.AddMonths(1).AddDays(-1);
        if (frecuencia == "mensual") return (primero, ultimo);
        return fecha.Day <= 15 ? (primero, primero.AddDays(14)) : (primero.AddDays(15), ultimo);
    }

    /// <summary>Días a pagar: el período completo vale 15 o 30 sin importar los días del mes; si entró o salió a la mitad, los calendario.</summary>
    public static decimal DiasTrabajados(Empleado e, DateTime inicio, DateTime fin, int diasPeriodo)
    {
        var desde = e.FechaIngreso.Date > inicio ? e.FechaIngreso.Date : inicio;
        var hasta = e.FechaSalida is { } s && s.Date < fin ? s.Date : fin;
        if (desde == inicio && hasta == fin) return diasPeriodo;
        return Math.Clamp((hasta - desde).Days + 1, 0, diasPeriodo);
    }
}

public static class PlanillaService
{
    public static ParametrosPlanilla Parametros(string frecuencia, int empleados)
    {
        var n = Marca.Datos;
        return new(frecuencia, n.InssLaboral, empleados < 50 ? n.InssPatronalMenor : n.InssPatronalMayor, n.Inatec, PlanillaDAO.Tramos());
    }

    /// <summary>Genera en borrador la planilla del período que contiene la fecha, con todos los empleados que trabajaron en él.</summary>
    public static int Generar(DateTime fecha)
    {
        var frecuencia = Marca.Datos.PlanillaFrecuencia;
        var (inicio, fin) = CalculoPlanilla.Periodo(fecha, frecuencia);
        if (PlanillaDAO.Traslape(inicio, fin) is { } existente)
            throw new InvalidOperationException($"Ya existe una planilla que cubre esas fechas ({existente.Periodo}).");
        var empleados = EmpleadosDAO.DelPeriodo(inicio, fin);
        if (empleados.Count == 0) throw new InvalidOperationException("No hay empleados activos en ese período.");
        var p = Parametros(frecuencia, empleados.Count);
        var lineas = empleados.Select(e =>
        {
            var l = new LineaPlanilla
            {
                IdEmpleado = e.Id, Empleado = e.Nombre, Cargo = e.Cargo, SalarioMensual = e.SalarioMensual,
                Dias = CalculoPlanilla.DiasTrabajados(e, inicio, fin, p.DiasPeriodo)
            };
            CalculoPlanilla.Calcular(l, p);
            return l;
        }).ToList();
        return PlanillaDAO.Crear(new Planilla { Frecuencia = frecuencia, PeriodoInicio = inicio, PeriodoFin = fin }, lineas);
    }

    /// <summary>Al iniciar sesión: si está activada la generación automática y falta la planilla del período, la crea.</summary>
    public static bool GenerarAutomatica()
    {
        if (!Marca.Datos.PlanillaAutomatica || !Sesion.Puede(Permisos.PlanillaGestionar)) return false;
        var (inicio, fin) = CalculoPlanilla.Periodo(DateTime.Today, Marca.Datos.PlanillaFrecuencia);
        if (PlanillaDAO.Traslape(inicio, fin) is not null || EmpleadosDAO.DelPeriodo(inicio, fin).Count == 0) return false;
        try
        {
            Generar(DateTime.Today);
            return true;
        }
        catch (Npgsql.PostgresException e) when (e.SqlState == Npgsql.PostgresErrorCodes.UniqueViolation)
        {
            return false;   // otro equipo la generó en el mismo instante
        }
    }
}
