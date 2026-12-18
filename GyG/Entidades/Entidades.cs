namespace GyG.Entidades;

public sealed class DatosNegocio
{
    public string Nombre { get; set; } = "Mi negocio";
    public string? Eslogan { get; set; }
    public string? Propietario { get; set; }
    public string? Ruc { get; set; }
    public string? Telefono { get; set; }
    public string? Email { get; set; }
    public string? Direccion { get; set; }
    public byte[]? Logo { get; set; }
    public string TituloFactura { get; set; } = "FACTURA";
    public string SerieFactura { get; set; } = "A";
    public string PieFactura { get; set; } = "¡Gracias por su compra!";
    public int UmbralStock { get; set; } = 10;
    public string PlanillaFrecuencia { get; set; } = "quincenal";
    public bool PlanillaAutomatica { get; set; }
    public decimal InssLaboral { get; set; } = 7m;
    public decimal InssPatronalMenor { get; set; } = 21.5m;
    public decimal InssPatronalMayor { get; set; } = 22.5m;
    public decimal Inatec { get; set; } = 2m;
}

public sealed class Producto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Descripcion { get; set; }
    public string? Categoria { get; set; }
    public decimal PrecioInventario { get; set; }
    public decimal PrecioVenta { get; set; }
    public int Stock { get; set; }
    public string? Codigo { get; set; }
    public DateTime? FechaVencimiento { get; set; }
    public decimal Iva { get; set; }
    public decimal Descuento { get; set; }
    public decimal PrecioFinal { get; set; }
    public override string ToString() => Nombre;
}

public sealed class Cliente
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Telefono { get; set; }
    public string? Ubicacion { get; set; }
}

public sealed class Proveedor
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Telefono { get; set; }
    public string? Direccion { get; set; }
    public override string ToString() => Nombre;
}

/// <summary>Encabezado común de factura y proforma para imprimir.</summary>
public sealed class Comprobante
{
    public int Id { get; set; }
    public DateTime Fecha { get; set; }
    public string Cliente { get; set; } = "";
    public string? Telefono { get; set; }
    public string? Ubicacion { get; set; }
    public string? EstadoPago { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Descuento { get; set; }
    public decimal Iva { get; set; }
    public decimal Total { get; set; }
    public List<LineaComprobante> Lineas { get; set; } = [];
}

public sealed class LineaComprobante
{
    public string Producto { get; set; } = "";
    public string? Descripcion { get; set; }
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal Iva { get; set; }
    public decimal Descuento { get; set; }
    public decimal Subtotal { get; set; }
}

public sealed class Gasto
{
    public int Id { get; set; }
    public DateTime Fecha { get; set; } = DateTime.Today;
    public int IdCategoria { get; set; }
    public string Descripcion { get; set; } = "";
    public decimal Monto { get; set; }
    public int? IdProveedor { get; set; }
    public string MetodoPago { get; set; } = "Efectivo";
    public string? Comprobante { get; set; }
    public bool Pagado { get; set; } = true;
    public bool Recurrente { get; set; }
    public int? IdPlanilla { get; set; }
}

public sealed class Empleado
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Cedula { get; set; }
    public string? NumeroInss { get; set; }
    public string? Cargo { get; set; }
    public string? Telefono { get; set; }
    public string? Direccion { get; set; }
    public string? Email { get; set; }
    public string? CuentaBancaria { get; set; }
    public decimal SalarioMensual { get; set; }
    public DateTime FechaIngreso { get; set; } = DateTime.Today;
    public DateTime? FechaSalida { get; set; }
    public bool Activo { get; set; } = true;
}

public sealed class Planilla
{
    public int Id { get; set; }
    public string Frecuencia { get; set; } = "quincenal";
    public DateTime PeriodoInicio { get; set; }
    public DateTime PeriodoFin { get; set; }
    public string Estado { get; set; } = "borrador";
    public bool EsBorrador => Estado == "borrador";
    public string Periodo => $"{PeriodoInicio:dd/MM/yyyy} al {PeriodoFin:dd/MM/yyyy}";
}

public sealed class LineaPlanilla
{
    public int Id { get; set; }
    public int IdEmpleado { get; set; }
    public string Empleado { get; set; } = "";
    public string? Cargo { get; set; }
    public decimal SalarioMensual { get; set; }
    // Datos que se pueden ajustar en el borrador
    public decimal Dias { get; set; }
    public decimal HorasExtra { get; set; }
    public decimal OtrosIngresos { get; set; }
    public decimal OtrasDeducciones { get; set; }
    // Resultado del cálculo
    public decimal SalarioOrdinario { get; set; }
    public decimal PagoHorasExtra { get; set; }
    public decimal TotalDevengado { get; set; }
    public decimal InssLaboral { get; set; }
    public decimal Ir { get; set; }
    public decimal Neto { get; set; }
    public decimal InssPatronal { get; set; }
    public decimal Inatec { get; set; }
    public decimal Vacaciones { get; set; }
    public decimal Aguinaldo { get; set; }
}

public sealed class TramoIr
{
    public decimal Desde { get; set; }
    public decimal ImpuestoBase { get; set; }
    public decimal Porcentaje { get; set; }
}

public sealed class Usuario
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string NombreCompleto { get; set; } = "";
    public int IdRol { get; set; }
    public bool Activo { get; set; } = true;
}

public sealed class Rol
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Descripcion { get; set; }
    public bool EsSistema { get; set; }
    public override string ToString() => Nombre;
}

public sealed class PermisoInfo
{
    public string Codigo { get; set; } = "";
    public string Modulo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public override string ToString() => $"{Modulo}: {Descripcion}";
}

/// <summary>Elemento para listas desplegables.</summary>
public sealed class Opcion
{
    public int? Id { get; set; }
    public string Nombre { get; set; } = "";
    public override string ToString() => Nombre;
}
