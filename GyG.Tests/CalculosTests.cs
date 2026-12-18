using GyG.Datos;
using GyG.Entidades;
using GyG.Negocio;
using GyG.Utils;

namespace GyG.Tests;

public class CalculosTests
{
    private static readonly TramoIr[] Tramos =
    [
        new() { Desde = 0, ImpuestoBase = 0, Porcentaje = 0 }, new() { Desde = 100000, ImpuestoBase = 0, Porcentaje = 15 }, new() { Desde = 200000, ImpuestoBase = 15000, Porcentaje = 20 },
        new() { Desde = 350000, ImpuestoBase = 45000, Porcentaje = 25 }, new() { Desde = 500000, ImpuestoBase = 82500, Porcentaje = 30 }
    ];
    private static readonly ParametrosPlanilla Mensual = new("mensual", 7, 21.5m, 2, Tramos), Quincenal = new("quincenal", 7, 21.5m, 2, Tramos);

    [Theory]
    [InlineData(3, 100, 0, 0, 300)]
    [InlineData(2, 100, 15, 0, 230)]
    [InlineData(1, 100, 15, 10, 103.5)]     // el IVA va después del descuento
    [InlineData(1, 0.1, 15, 0, 0.12)]
    public void Linea_de_venta(int cantidad, decimal precio, decimal iva, decimal descuento, decimal total) =>
        Assert.Equal(total, new ProductoCarrito { Cantidad = cantidad, PrecioUnitario = precio, IVA = iva, Descuento = descuento }.Subtotal);

    [Theory]
    [InlineData(100000, 0)]
    [InlineData(150000, 7500)]
    [InlineData(200000, 15000)]
    [InlineData(350000, 45000)]
    [InlineData(500000, 82500)]
    [InlineData(600000, 112500)]
    public void Ir_anual(decimal renta, decimal impuesto) => Assert.Equal(impuesto, CalculoPlanilla.IrAnual(renta, Tramos));

    [Fact]
    public void Planilla_mensual_de_20000()
    {
        var l = new LineaPlanilla { Empleado = "A", SalarioMensual = 20000, Dias = 30 };
        CalculoPlanilla.Calcular(l, Mensual);
        // Neto de INSS 18,600 x 12 = 223,200 -> 15,000 + 20 % de 23,200 = 19,640 / 12
        Assert.Equal((1400m, 1636.67m, 16963.33m), (l.InssLaboral, l.Ir, l.Neto));
        Assert.Equal((4300m, 400m, 1666.67m), (l.InssPatronal, l.Inatec, l.Aguinaldo));
    }

    [Fact]
    public void Dos_quincenas_equivalen_a_un_mes()
    {
        var l = new LineaPlanilla { Empleado = "A", SalarioMensual = 20000, Dias = 15 };
        CalculoPlanilla.Calcular(l, Quincenal);
        Assert.Equal((10000m, 700m, 818.33m), (l.TotalDevengado, l.InssLaboral, l.Ir));
    }

    [Fact]
    public void Horas_extra_pagan_inss_e_ir()
    {
        var l = new LineaPlanilla { Empleado = "A", SalarioMensual = 24000, Dias = 30, HorasExtra = 10 };
        CalculoPlanilla.Calcular(l, Mensual);
        Assert.Equal(2000m, l.PagoHorasExtra);              // 24000/240 x 2 x 10
        Assert.Equal(1820m, l.InssLaboral);                 // 7 % de 26000
        Assert.Equal(2752.67m, l.Ir);                       // (15000 + 20 % de 67840) / 12 + 20 % de 1860
    }

    [Fact]
    public void Salario_bajo_no_paga_ir_y_deducciones_excesivas_fallan()
    {
        var l = new LineaPlanilla { Empleado = "A", SalarioMensual = 8000, Dias = 30 };
        CalculoPlanilla.Calcular(l, Mensual);
        Assert.Equal((0m, 7440m), (l.Ir, l.Neto));
        l.OtrasDeducciones = 7440.01m;
        Assert.Throws<InvalidOperationException>(() => CalculoPlanilla.Calcular(l, Mensual));
    }

    [Theory]
    [InlineData("2026-02-10", "quincenal", "2026-02-01", "2026-02-15")]
    [InlineData("2026-02-16", "quincenal", "2026-02-16", "2026-02-28")]
    [InlineData("2026-01-31", "quincenal", "2026-01-16", "2026-01-31")]
    [InlineData("2028-02-10", "mensual", "2028-02-01", "2028-02-29")]
    public void Periodos(string fecha, string frecuencia, string inicio, string fin) =>
        Assert.Equal((DateTime.Parse(inicio), DateTime.Parse(fin)), CalculoPlanilla.Periodo(DateTime.Parse(fecha), frecuencia));

    [Fact]
    public void Dias_proporcionales()
    {
        var (i, f) = (new DateTime(2026, 2, 16), new DateTime(2026, 2, 28));
        Assert.Equal(15, CalculoPlanilla.DiasTrabajados(new Empleado { FechaIngreso = new(2020, 1, 1) }, i, f, 15));        // febrero completo paga 15
        Assert.Equal(9, CalculoPlanilla.DiasTrabajados(new Empleado { FechaIngreso = new(2026, 2, 20) }, i, f, 15));
        Assert.Equal(3, CalculoPlanilla.DiasTrabajados(new Empleado { FechaIngreso = new(2020, 1, 1), FechaSalida = new(2026, 2, 18) }, i, f, 15));
    }

    [Fact]
    public void Csv_neutraliza_formulas()
    {
        var csv = Formato.Csv(["a"], [["=1+1"], [true], [null], ["di \"hola\""]]).Split(Environment.NewLine);
        Assert.Equal(["a", "'=1+1", "Sí", "", "\"di \"\"hola\"\"\"", ""], csv);
    }

    [Fact]
    public void La_nube_exige_certificado() =>
        Assert.Throws<InvalidDataException>(() => new ConfiguracionConexion { Modo = "nube", Clave = "x" }.Validar());
}
