using System.Data;
using System.Text.Json;
using Dapper;
using GyG.Entidades;

namespace GyG.Datos;

public static class NegocioDAO
{
    public static DatosNegocio Obtener() => Db.Uno<DatosNegocio>("SELECT * FROM negocio WHERE id = 1") ?? new();

    public static void Guardar(DatosNegocio n) => Db.EjecutarUno("""
        UPDATE negocio SET nombre=@Nombre, eslogan=@Eslogan, propietario=@Propietario, ruc=@Ruc, telefono=@Telefono, email=@Email,
            direccion=@Direccion, logo=@Logo::bytea, titulo_factura=@TituloFactura, serie_factura=@SerieFactura, pie_factura=@PieFactura,
            umbral_stock=@UmbralStock, planilla_frecuencia=@PlanillaFrecuencia, planilla_automatica=@PlanillaAutomatica,
            inss_laboral=@InssLaboral, inss_patronal_menor=@InssPatronalMenor, inss_patronal_mayor=@InssPatronalMayor, inatec=@Inatec,
            actualizado_en=LOCALTIMESTAMP
        WHERE id = 1
        """, n);

    public static DateTime? UltimoRespaldo() => Db.Uno<DateTime?>("SELECT max(fecha) FROM respaldo");
}

public static class UsuariosDAO
{
    public static bool RequiereConfiguracion() => Db.Escalar<bool>("SELECT fn_requiere_configuracion()");
    public static void ConfiguracionInicial(string negocio, string usuario, string nombre, string clave) =>
        Db.Ejecutar("SELECT fn_configuracion_inicial(@negocio, @usuario, @nombre, @clave)", new { negocio, usuario, nombre, clave });

    public sealed class ResultadoLogin
    {
        public string Estado { get; set; } = "";
        public string? Token { get; set; }
        public int Id { get; set; }
        public string? Username { get; set; }
        public string? NombreCompleto { get; set; }
        public string? Rol { get; set; }
        public bool DebeCambiarClave { get; set; }
        public string[]? Permisos { get; set; }
    }

    public static ResultadoLogin Login(string usuario, string clave) =>
        Db.Uno<ResultadoLogin>("SELECT * FROM fn_login(@usuario, @clave, @equipo)", new { usuario, clave, equipo = Conexion.Equipo })!;
    public static void CerrarSesion() => Db.Ejecutar("SELECT fn_cerrar_sesion()");
    public static void CambiarMiClave(string actual, string nueva) => Db.Ejecutar("SELECT fn_cambiar_mi_clave(@actual, @nueva)", new { actual, nueva });

    public static DataTable Listar() => Db.Tabla("""
        SELECT u.id, u.username, u.nombre_completo, r.nombre AS rol, u.id_rol, u.activo, u.ultimo_acceso,
               coalesce(u.bloqueado_hasta > LOCALTIMESTAMP, FALSE) AS bloqueado
        FROM usuario u JOIN rol r ON r.id = u.id_rol ORDER BY u.activo DESC, u.username
        """);
    public static int Guardar(Usuario u, string? clave) => Db.Escalar<int>(
        "SELECT fn_guardar_usuario(@Id, @Username, @NombreCompleto, @IdRol, @Activo, @Clave)",
        new { Id = u.Id == 0 ? (int?)null : u.Id, u.Username, u.NombreCompleto, u.IdRol, u.Activo, Clave = clave });

    public static List<Rol> Roles() => Db.Lista<Rol>("SELECT * FROM rol ORDER BY es_sistema DESC, nombre");
    public static List<PermisoInfo> Permisos() => Db.Lista<PermisoInfo>("SELECT * FROM permiso ORDER BY orden");
    public static HashSet<string> PermisosDeRol(int id) => [.. Db.Lista<string>("SELECT permiso FROM rol_permiso WHERE id_rol = @id", new { id })];
    public static int GuardarRol(int? id, string nombre, string? descripcion, string[] permisos) =>
        Db.Escalar<int>("SELECT fn_guardar_rol(@id, @nombre, @descripcion, @permisos)", new { id, nombre, descripcion, permisos });
    public static void EliminarRol(int id) => Db.Ejecutar("SELECT fn_eliminar_rol(@id)", new { id });
}

public static class InventarioDAO
{
    private const string Campos = "id, nombre, descripcion, categoria, precio_inventario, precio_venta, stock, codigo, fecha_vencimiento, iva, descuento, precio_final";

    public static List<Producto> Listar() => Db.Lista<Producto>($"SELECT {Campos} FROM producto WHERE activo ORDER BY nombre");
    public static Producto? PorCodigo(string codigo) => Db.Uno<Producto>($"SELECT {Campos} FROM producto WHERE activo AND codigo = @codigo", new { codigo });

    /// <summary>En productos existentes el stock se ajusta de forma relativa: no pisa ventas hechas con la pantalla abierta.</summary>
    public static void Guardar(Producto p, int ajusteStock = 0)
    {
        if (p.Id == 0)
            Db.EjecutarUno("""
                INSERT INTO producto (nombre, descripcion, categoria, precio_inventario, precio_venta, stock, codigo, fecha_vencimiento, iva, descuento)
                VALUES (@Nombre, @Descripcion, @Categoria, @PrecioInventario, @PrecioVenta, @Stock, @Codigo, @FechaVencimiento::date, @Iva, @Descuento)
                """, p);
        else
            Db.EjecutarUno("""
                UPDATE producto SET nombre=@Nombre, descripcion=@Descripcion, categoria=@Categoria, precio_inventario=@PrecioInventario,
                    precio_venta=@PrecioVenta, codigo=@Codigo, fecha_vencimiento=@FechaVencimiento::date, iva=@Iva, descuento=@Descuento,
                    stock=stock + @ajusteStock
                WHERE id=@Id AND activo
                """, Con(p, new { ajusteStock }));
    }

    /// <summary>Baja lógica: las facturas anteriores siguen mostrando el producto.</summary>
    public static void Eliminar(int id) => Db.EjecutarUno("UPDATE producto SET activo = FALSE WHERE id = @id AND activo", new { id });

    private static DynamicParameters Con(object a, object b)
    {
        var d = new DynamicParameters(a);
        d.AddDynamicParams(b);
        return d;
    }

    public static List<string> Categorias() => Db.Lista<string>("SELECT nombre FROM categoria ORDER BY nombre");
    public static DataTable TablaCategorias() => Db.Tabla("SELECT id, nombre FROM categoria ORDER BY nombre");
    public static void CrearCategoria(string nombre) => Db.EjecutarUno("INSERT INTO categoria (nombre) VALUES (@nombre)", new { nombre });
    public static void RenombrarCategoria(int id, string nombre) => Db.EnTransaccion((c, t) =>
    {
        var anterior = c.ExecuteScalar<string>("SELECT nombre FROM categoria WHERE id=@id", new { id }, t);
        if (c.Execute("UPDATE categoria SET nombre=@nombre WHERE id=@id", new { id, nombre }, t) != 1)
            throw new InvalidOperationException("La categoría ya no existe o no tiene permiso.");
        return c.Execute("UPDATE producto SET categoria=@nombre WHERE categoria=@anterior", new { nombre, anterior }, t);
    });
    public static void EliminarCategoria(int id) => Db.EjecutarUno("DELETE FROM categoria WHERE id=@id", new { id });
}

public static class ClientesDAO
{
    public static DataTable Resumen() => Db.Tabla("""
        SELECT c.id, c.nombre, c.telefono, c.ubicacion, count(f.id) AS numero_compras, coalesce(sum(f.total), 0) AS total_compras,
               count(f.id) FILTER (WHERE NOT f.pagado) AS creditos_activos,
               coalesce(sum(f.total) FILTER (WHERE NOT f.pagado), 0) AS saldo, min(f.fecha) FILTER (WHERE NOT f.pagado) AS credito_mas_antiguo
        FROM cliente c LEFT JOIN factura f ON f.id_cliente = c.id GROUP BY c.id ORDER BY c.nombre
        """);
    public static List<Cliente> Listar() => Db.Lista<Cliente>("SELECT * FROM cliente ORDER BY nombre");
    public static void Guardar(Cliente c) => Db.EjecutarUno(c.Id == 0
        ? "INSERT INTO cliente (nombre, telefono, ubicacion) VALUES (@Nombre, @Telefono, @Ubicacion)"
        : "UPDATE cliente SET nombre=@Nombre, telefono=@Telefono, ubicacion=@Ubicacion WHERE id=@Id", c);
}

public static class VentasDAO
{
    internal static string Detalles(IEnumerable<(int Id, int Cantidad)> lineas) =>
        JsonSerializer.Serialize(lineas.Select(l => new { id = l.Id, cantidad = l.Cantidad }));

    public static int Registrar(string cliente, string telefono, string ubicacion, string estadoPago, IEnumerable<(int, int)> lineas) =>
        Db.Escalar<int>("SELECT fn_registrar_venta(@cliente, @telefono, @ubicacion, @estadoPago, @detalles::jsonb)",
            new { cliente, telefono, ubicacion, estadoPago, detalles = Detalles(lineas) });

    public static DataTable Historial(DateTime desde, DateTime hasta, string filtro, bool soloCreditos) => Db.Tabla("""
        SELECT f.id, f.fecha, c.nombre AS cliente, c.telefono, f.estado_pago, f.pagado, f.total, u.username AS vendedor
        FROM factura f JOIN cliente c ON c.id = f.id_cliente LEFT JOIN usuario u ON u.id = f.id_usuario
        WHERE ((f.fecha >= @desde AND f.fecha < @hasta AND NOT @soloCreditos) OR (@soloCreditos AND NOT f.pagado))
          AND (@filtro = '' OR f.id::text = @filtro OR c.nombre ILIKE '%' || @filtro || '%' OR c.telefono ILIKE '%' || @filtro || '%')
        ORDER BY f.id DESC LIMIT 1000
        """, new { desde = desde.Date, hasta = hasta.Date.AddDays(1), filtro, soloCreditos });

    public static void PagarCredito(int id) => Db.Ejecutar("SELECT fn_pagar_credito(@id)", new { id });

    public static Comprobante Obtener(int id)
    {
        var f = Db.Uno<Comprobante>("""
            SELECT f.*, c.nombre AS cliente, c.telefono, c.ubicacion FROM factura f JOIN cliente c ON c.id = f.id_cliente WHERE f.id = @id
            """, new { id }) ?? throw new InvalidOperationException("La factura no existe.");
        f.Lineas = Db.Lista<LineaComprobante>("""
            SELECT p.nombre AS producto, p.descripcion, d.cantidad, d.precio_unitario, d.iva, d.descuento, d.subtotal
            FROM factura_detalle d JOIN producto p ON p.id = d.id_producto WHERE d.id_factura = @id ORDER BY d.id
            """, new { id });
        return f;
    }
}

public static class ProformasDAO
{
    public static int Registrar(string cliente, string telefono, string ubicacion, IEnumerable<(int, int)> lineas) =>
        Db.Escalar<int>("SELECT fn_registrar_proforma(@cliente, @telefono, @ubicacion, @detalles::jsonb)",
            new { cliente, telefono, ubicacion, detalles = VentasDAO.Detalles(lineas) });

    public static DataTable Listar() => Db.Tabla("""
        SELECT p.id, p.fecha, c.nombre AS cliente, c.telefono, p.total, p.estado
        FROM proforma p JOIN cliente c ON c.id = p.id_cliente ORDER BY p.id DESC LIMIT 1000
        """);

    public static int Completar(int id, string estadoPago) => Db.Escalar<int>("SELECT fn_completar_proforma(@id, @estadoPago)", new { id, estadoPago });

    public static Comprobante Obtener(int id)
    {
        var f = Db.Uno<Comprobante>("""
            SELECT p.*, c.nombre AS cliente, c.telefono, c.ubicacion FROM proforma p JOIN cliente c ON c.id = p.id_cliente WHERE p.id = @id
            """, new { id }) ?? throw new InvalidOperationException("La proforma no existe.");
        f.Lineas = Db.Lista<LineaComprobante>("""
            SELECT p.nombre AS producto, p.descripcion, d.cantidad, d.precio_unitario, d.iva, d.descuento, d.subtotal
            FROM proforma_detalle d JOIN producto p ON p.id = d.id_producto WHERE d.id_proforma = @id ORDER BY d.id
            """, new { id });
        return f;
    }
}

public static class PedidosDAO
{
    public sealed record LineaPedido(int IdProducto, int Cantidad, decimal PrecioCompra, decimal PrecioVenta);

    public static List<Proveedor> Proveedores() => Db.Lista<Proveedor>("SELECT id, nombre, telefono, direccion FROM proveedor ORDER BY nombre");
    public static DataTable TablaProveedores() => Db.Tabla("SELECT id, nombre, telefono, direccion FROM proveedor ORDER BY nombre");
    public static void GuardarProveedor(Proveedor p) => Db.EjecutarUno(p.Id == 0
        ? "INSERT INTO proveedor (nombre, telefono, direccion) VALUES (@Nombre, @Telefono, @Direccion)"
        : "UPDATE proveedor SET nombre=@Nombre, telefono=@Telefono, direccion=@Direccion WHERE id=@Id", p);
    public static void EliminarProveedor(int id) => Db.EjecutarUno("DELETE FROM proveedor WHERE id=@id", new { id });

    public static DataTable Listar() => Db.Tabla("""
        SELECT p.id, p.fecha_solicitud, pr.nombre AS proveedor, p.estado, p.fecha_recibido,
               coalesce(sum(d.cantidad), 0) AS unidades, coalesce(sum(d.precio_compra * d.cantidad), 0) AS total_compra
        FROM pedido p JOIN proveedor pr ON pr.id = p.id_proveedor LEFT JOIN pedido_detalle d ON d.id_pedido = p.id
        GROUP BY p.id, pr.nombre ORDER BY (p.estado = 'solicitado') DESC, p.id DESC
        """);

    /// <summary>Productos bajo el umbral que no estén ya en un pedido pendiente.</summary>
    public static DataTable PorReabastecer(int umbral) => Db.Tabla("""
        SELECT p.id, p.nombre, p.descripcion, p.stock, p.precio_inventario, p.precio_venta, greatest(@umbral * 2 - p.stock, 1) AS cantidad
        FROM producto p WHERE p.activo AND p.stock <= @umbral AND NOT EXISTS (
            SELECT 1 FROM pedido_detalle d JOIN pedido o ON o.id = d.id_pedido WHERE d.id_producto = p.id AND o.estado = 'solicitado')
        ORDER BY p.stock, p.nombre
        """, new { umbral });

    public static int Crear(int idProveedor, IReadOnlyCollection<LineaPedido> lineas) => Db.EnTransaccion((c, t) =>
    {
        if (lineas.Count == 0) throw new InvalidOperationException("Seleccione al menos un producto.");
        var id = c.ExecuteScalar<int>("INSERT INTO pedido (id_proveedor) VALUES (@idProveedor) RETURNING id", new { idProveedor }, t);
        c.Execute("""
            INSERT INTO pedido_detalle (id_pedido, id_producto, cantidad, precio_compra, precio_venta)
            VALUES (@id, @IdProducto, @Cantidad, @PrecioCompra, @PrecioVenta)
            """, lineas.Select(l => new { id, l.IdProducto, l.Cantidad, l.PrecioCompra, l.PrecioVenta }), t);
        return id;
    });

    public static void Recibir(int id) => Db.Ejecutar("SELECT fn_recibir_pedido(@id)", new { id });

    public static (string Proveedor, DateTime Fecha, List<LineaComprobante> Lineas) Obtener(int id)
    {
        var p = Db.Uno<Comprobante>("SELECT p.id, p.fecha_solicitud AS fecha, pr.nombre AS cliente FROM pedido p JOIN proveedor pr ON pr.id = p.id_proveedor WHERE p.id=@id",
            new { id }) ?? throw new InvalidOperationException("El pedido no existe.");
        return (p.Cliente, p.Fecha, Db.Lista<LineaComprobante>("""
            SELECT p.nombre AS producto, p.descripcion, d.cantidad, d.precio_compra AS precio_unitario, d.cantidad * d.precio_compra AS subtotal
            FROM pedido_detalle d JOIN producto p ON p.id = d.id_producto WHERE d.id_pedido=@id ORDER BY d.id
            """, new { id }));
    }
}

public static class CostosDAO
{
    public static List<Opcion> Categorias() => Db.Lista<Opcion>("SELECT id, nombre FROM categoria_gasto ORDER BY nombre");
    public static void CrearCategoria(string nombre) => Db.EjecutarUno("INSERT INTO categoria_gasto (nombre) VALUES (@nombre)", new { nombre });

    public static DataTable Listar(DateTime desde, DateTime hasta, int? categoria) => Db.Tabla("""
        SELECT g.id, g.fecha, k.nombre AS categoria, g.descripcion, p.nombre AS proveedor, g.metodo_pago, g.comprobante, g.monto,
               g.pagado, g.recurrente, g.id_planilla IS NOT NULL AS de_planilla
        FROM gasto g JOIN categoria_gasto k ON k.id = g.id_categoria LEFT JOIN proveedor p ON p.id = g.id_proveedor
        WHERE g.fecha BETWEEN @desde AND @hasta AND (@categoria::int IS NULL OR g.id_categoria = @categoria)
        ORDER BY g.fecha DESC, g.id DESC
        """, new { desde = desde.Date, hasta = hasta.Date, categoria });

    public sealed class Resumen
    {
        public decimal Operativos { get; set; }
        public decimal Planilla { get; set; }
        public decimal Pendiente { get; set; }
        public decimal CostoVentas { get; set; }
    }

    public static Resumen Totales(DateTime desde, DateTime hasta) => Db.Uno<Resumen>("""
        SELECT coalesce(sum(monto) FILTER (WHERE id_planilla IS NULL), 0) AS operativos,
               coalesce(sum(monto) FILTER (WHERE id_planilla IS NOT NULL), 0) AS planilla,
               coalesce(sum(monto) FILTER (WHERE NOT pagado), 0) AS pendiente,
               (SELECT coalesce(sum(d.cantidad * d.costo_unitario), 0) FROM factura_detalle d JOIN factura f ON f.id = d.id_factura
                WHERE f.fecha >= @desde AND f.fecha < @fin) AS costo_ventas
        FROM gasto WHERE fecha >= @desde AND fecha < @fin
        """, new { desde = desde.Date, fin = hasta.Date.AddDays(1) })!;

    public static Gasto Obtener(int id) => Db.Uno<Gasto>("SELECT * FROM gasto WHERE id=@id", new { id }) ?? throw new InvalidOperationException("El costo ya no existe.");

    public static void Guardar(Gasto g) => Db.EjecutarUno(g.Id == 0
        ? """
          INSERT INTO gasto (fecha, id_categoria, descripcion, monto, id_proveedor, metodo_pago, comprobante, pagado, recurrente, id_usuario)
          VALUES (@Fecha::date, @IdCategoria, @Descripcion, @Monto, @IdProveedor, @MetodoPago, @Comprobante, @Pagado, @Recurrente, usuario_actual())
          """
        : """
          UPDATE gasto SET fecha=@Fecha::date, id_categoria=@IdCategoria, descripcion=@Descripcion, monto=@Monto, id_proveedor=@IdProveedor,
              metodo_pago=@MetodoPago, comprobante=@Comprobante, pagado=@Pagado, recurrente=@Recurrente WHERE id=@Id
          """, g);
    public static void Eliminar(int id) => Db.EjecutarUno("DELETE FROM gasto WHERE id=@id", new { id });
    public static int GenerarRecurrentes(DateTime mes) => Db.Escalar<int>("SELECT fn_generar_recurrentes(@mes::date)", new { mes = mes.Date });
}

public static class EmpleadosDAO
{
    public static List<Empleado> Listar(bool soloActivos) =>
        Db.Lista<Empleado>("SELECT * FROM empleado WHERE activo OR NOT @soloActivos ORDER BY activo DESC, nombre", new { soloActivos });

    /// <summary>Quienes trabajaron al menos un día del período (incluye a quien salió a mitad de él).</summary>
    public static List<Empleado> DelPeriodo(DateTime inicio, DateTime fin) => Db.Lista<Empleado>("""
        SELECT * FROM empleado WHERE fecha_ingreso <= @fin AND ((activo AND fecha_salida IS NULL) OR fecha_salida >= @inicio) ORDER BY nombre
        """, new { inicio = inicio.Date, fin = fin.Date });

    public static void Guardar(Empleado e) => Db.EjecutarUno(e.Id == 0
        ? """
          INSERT INTO empleado (nombre, cedula, numero_inss, cargo, telefono, direccion, email, cuenta_bancaria, salario_mensual, fecha_ingreso)
          VALUES (@Nombre, @Cedula, @NumeroInss, @Cargo, @Telefono, @Direccion, @Email, @CuentaBancaria, @SalarioMensual, @FechaIngreso::date)
          """
        : """
          UPDATE empleado SET nombre=@Nombre, cedula=@Cedula, numero_inss=@NumeroInss, cargo=@Cargo, telefono=@Telefono, direccion=@Direccion,
              email=@Email, cuenta_bancaria=@CuentaBancaria, salario_mensual=@SalarioMensual, fecha_ingreso=@FechaIngreso::date WHERE id=@Id
          """, e);
    public static void DarDeBaja(int id, DateTime salida) =>
        Db.EjecutarUno("UPDATE empleado SET activo=FALSE, fecha_salida=@salida::date WHERE id=@id AND activo", new { id, salida = salida.Date });
    public static void Reactivar(int id) => Db.EjecutarUno("UPDATE empleado SET activo=TRUE, fecha_salida=NULL WHERE id=@id AND NOT activo", new { id });
}

public static class PlanillaDAO
{
    public static List<TramoIr> Tramos() => Db.Lista<TramoIr>("SELECT * FROM tramo_ir ORDER BY desde");

    public static void GuardarTramos(IReadOnlyCollection<TramoIr> tramos) => Db.EnTransaccion((c, t) =>
    {
        if (!tramos.Any(x => x.Desde == 0)) throw new InvalidOperationException("La tabla de IR debe tener un tramo que empiece en 0.");
        c.Execute("DELETE FROM tramo_ir", transaction: t);
        return c.Execute("INSERT INTO tramo_ir (desde, impuesto_base, porcentaje) VALUES (@Desde, @ImpuestoBase, @Porcentaje)", tramos, t);
    });

    public static DataTable Listar() => Db.Tabla("""
        SELECT p.id, p.periodo_inicio, p.periodo_fin, p.frecuencia, p.estado, count(d.id) AS empleados,
               coalesce(sum(d.total_devengado), 0) AS devengado, coalesce(sum(d.neto), 0) AS neto,
               coalesce(sum(d.total_devengado + d.inss_patronal + d.inatec), 0) AS costo_total
        FROM planilla p LEFT JOIN planilla_detalle d ON d.id_planilla = p.id GROUP BY p.id ORDER BY p.periodo_inicio DESC
        """);
    public static Planilla Obtener(int id) => Db.Uno<Planilla>("SELECT * FROM planilla WHERE id=@id", new { id }) ?? throw new InvalidOperationException("La planilla ya no existe.");
    public static Planilla? Traslape(DateTime inicio, DateTime fin) => Db.Uno<Planilla>(
        "SELECT * FROM planilla WHERE periodo_inicio <= @fin AND periodo_fin >= @inicio ORDER BY id LIMIT 1", new { inicio = inicio.Date, fin = fin.Date });
    public static List<LineaPlanilla> Lineas(int id) => Db.Lista<LineaPlanilla>("SELECT * FROM planilla_detalle WHERE id_planilla=@id ORDER BY empleado", new { id });

    public static int Crear(Planilla p, List<LineaPlanilla> lineas) => Db.EnTransaccion((c, t) =>
    {
        var id = c.ExecuteScalar<int>("""
            INSERT INTO planilla (frecuencia, periodo_inicio, periodo_fin) VALUES (@Frecuencia, @PeriodoInicio::date, @PeriodoFin::date) RETURNING id
            """, p, t);
        foreach (var l in lineas)
        {
            var dp = new DynamicParameters(l);
            dp.Add("IdPlanilla", id);
            c.Execute("""
                INSERT INTO planilla_detalle (id_planilla, id_empleado, empleado, cargo, salario_mensual, dias, horas_extra, otros_ingresos, otras_deducciones,
                    salario_ordinario, pago_horas_extra, total_devengado, inss_laboral, ir, neto, inss_patronal, inatec, vacaciones, aguinaldo)
                VALUES (@IdPlanilla, @IdEmpleado, @Empleado, @Cargo, @SalarioMensual, @Dias, @HorasExtra, @OtrosIngresos, @OtrasDeducciones,
                    @SalarioOrdinario, @PagoHorasExtra, @TotalDevengado, @InssLaboral, @Ir, @Neto, @InssPatronal, @Inatec, @Vacaciones, @Aguinaldo)
                """, dp, t);
        }
        return id;
    });

    public static void ActualizarLinea(LineaPlanilla l) => Db.EjecutarUno("""
        UPDATE planilla_detalle SET dias=@Dias, horas_extra=@HorasExtra, otros_ingresos=@OtrosIngresos, otras_deducciones=@OtrasDeducciones,
            salario_ordinario=@SalarioOrdinario, pago_horas_extra=@PagoHorasExtra, total_devengado=@TotalDevengado, inss_laboral=@InssLaboral,
            ir=@Ir, neto=@Neto, inss_patronal=@InssPatronal, inatec=@Inatec, vacaciones=@Vacaciones, aguinaldo=@Aguinaldo WHERE id=@Id
        """, l);
    public static void Aprobar(int id) => Db.Ejecutar("SELECT fn_aprobar_planilla(@id)", new { id });
    public static void Eliminar(int id) => Db.EjecutarUno("DELETE FROM planilla WHERE id=@id", new { id });
}

public static class AuditoriaDAO
{
    /// <summary>Valores existentes para los filtros. La columna nunca viene del usuario.</summary>
    public static List<string> Valores(string columna) => columna is "usuario" or "accion" or "tabla"
        ? Db.Lista<string>($"SELECT DISTINCT {columna} FROM auditoria WHERE {columna} IS NOT NULL ORDER BY 1") : throw new ArgumentOutOfRangeException(nameof(columna));

    public static DataTable Buscar(DateTime desde, DateTime hasta, string? usuario, string? tabla, string? accion) => Db.Tabla("""
        SELECT id, fecha, usuario, accion, tabla, registro_id, datos_anteriores::text AS antes, datos_nuevos::text AS despues
        FROM auditoria WHERE fecha >= @desde AND fecha < @hasta AND (@usuario::text IS NULL OR usuario = @usuario)
          AND (@tabla::text IS NULL OR tabla = @tabla) AND (@accion::text IS NULL OR accion = @accion)
        ORDER BY id DESC LIMIT 2000
        """, new { desde = desde.Date, hasta = hasta.Date.AddDays(1), usuario, tabla, accion });
}

public static class ReportesDAO
{
    public sealed class Resultados
    {
        public decimal Ventas { get; set; }
        public decimal IvaCobrado { get; set; }
        public decimal CostoVentas { get; set; }
        public decimal Gastos { get; set; }
        public decimal UtilidadBruta => Ventas - CostoVentas;
        public decimal AntesDeImpuesto => UtilidadBruta - Gastos;
        public decimal ImpuestoEstimado => Math.Round(Math.Max(AntesDeImpuesto, 0) * 0.30m, 2);
        public decimal UtilidadNeta => AntesDeImpuesto - ImpuestoEstimado;
    }

    private static object Rango(DateTime desde, DateTime hasta) => new { desde = desde.Date, fin = hasta.Date.AddDays(1) };

    public static Resultados EstadoResultados(DateTime desde, DateTime hasta) => Db.Uno<Resultados>("""
        SELECT (SELECT coalesce(sum(subtotal - descuento), 0) FROM factura WHERE fecha >= @desde AND fecha < @fin) AS ventas,
               (SELECT coalesce(sum(iva), 0) FROM factura WHERE fecha >= @desde AND fecha < @fin) AS iva_cobrado,
               (SELECT coalesce(sum(d.cantidad * d.costo_unitario), 0) FROM factura_detalle d JOIN factura f ON f.id = d.id_factura
                WHERE f.fecha >= @desde AND f.fecha < @fin) AS costo_ventas,
               (SELECT coalesce(sum(monto), 0) FROM gasto WHERE fecha >= @desde AND fecha < @fin) AS gastos
        """, Rango(desde, hasta))!;

    public static DataTable GastosPorCategoria(DateTime desde, DateTime hasta) => Db.Tabla("""
        SELECT k.nombre AS categoria, sum(g.monto) AS monto FROM gasto g JOIN categoria_gasto k ON k.id = g.id_categoria
        WHERE g.fecha >= @desde AND g.fecha < @fin GROUP BY 1 ORDER BY 2 DESC
        """, Rango(desde, hasta));

    public static DataTable Balance() => Db.Tabla("""
        WITH b AS (SELECT (SELECT coalesce(sum(greatest(stock, 0) * precio_inventario), 0) FROM producto WHERE activo) AS inventario,
                          (SELECT coalesce(sum(total), 0) FROM factura WHERE NOT pagado) AS por_cobrar,
                          (SELECT coalesce(sum(monto), 0) FROM gasto WHERE NOT pagado) AS por_pagar)
        SELECT cuenta, monto FROM b, LATERAL (VALUES (1, 'Inventario (a costo)', inventario), (2, 'Cuentas por cobrar (créditos)', por_cobrar),
            (3, 'Total activos', inventario + por_cobrar), (4, 'Cuentas por pagar (costos pendientes)', por_pagar),
            (5, 'Patrimonio estimado (sin caja ni bancos)', inventario + por_cobrar - por_pagar)) v(orden, cuenta, monto) ORDER BY orden
        """);

    public static DataTable LibroDiario(DateTime desde, DateTime hasta) => Db.Tabla("""
        SELECT fecha, descripcion, ingreso, egreso FROM (
            SELECT fecha, 'Venta, factura N° ' || id || ' (' || estado_pago || ')' AS descripcion, total AS ingreso, 0::numeric AS egreso FROM factura
            UNION ALL SELECT fecha::timestamp, descripcion, 0, monto FROM gasto) m
        WHERE fecha >= @desde AND fecha < @fin ORDER BY fecha DESC
        """, Rango(desde, hasta));

    public static DataTable VentasPorProducto(DateTime desde, DateTime hasta) => Db.Tabla("""
        SELECT p.nombre AS producto, sum(d.cantidad) AS unidades, sum(round(d.cantidad * d.precio_unitario * (1 - d.descuento / 100), 2)) AS ventas,
               sum(d.cantidad * d.costo_unitario) AS costo,
               sum(round(d.cantidad * d.precio_unitario * (1 - d.descuento / 100), 2) - d.cantidad * d.costo_unitario) AS utilidad
        FROM factura_detalle d JOIN factura f ON f.id = d.id_factura JOIN producto p ON p.id = d.id_producto
        WHERE f.fecha >= @desde AND f.fecha < @fin GROUP BY p.id, p.nombre ORDER BY ventas DESC
        """, Rango(desde, hasta));

    public static DataTable FlujoCaja(DateTime desde, DateTime hasta) => Db.Tabla("""
        SELECT dia, sum(ingresos) AS ingresos, sum(egresos) AS egresos, sum(ingresos - egresos) AS neto FROM (
            SELECT fecha_pago::date AS dia, total AS ingresos, 0::numeric AS egresos FROM factura WHERE pagado
            UNION ALL SELECT fecha, 0, monto FROM gasto WHERE pagado) m
        WHERE dia >= @desde AND dia < @fin GROUP BY dia ORDER BY dia DESC
        """, Rango(desde, hasta));

    public static DataTable VentasPorMes() => Db.Tabla("""
        SELECT to_char(m, 'MM/YY') AS etiqueta, coalesce((SELECT sum(total) FROM factura WHERE fecha >= m AND fecha < m + interval '1 month'), 0) AS valor
        FROM generate_series(date_trunc('month', LOCALTIMESTAMP) - interval '11 months', date_trunc('month', LOCALTIMESTAMP), interval '1 month') m ORDER BY m
        """);

    public static DataTable MejoresClientes(DateTime desde, DateTime hasta) => Db.Tabla("""
        SELECT c.nombre AS etiqueta, sum(f.total) AS valor FROM factura f JOIN cliente c ON c.id = f.id_cliente
        WHERE f.fecha >= @desde AND f.fecha < @fin GROUP BY c.id, c.nombre ORDER BY 2 DESC LIMIT 7
        """, Rango(desde, hasta));

    public static DataTable DiasConMasVentas(DateTime desde, DateTime hasta) => Db.Tabla("""
        SELECT to_char(fecha, 'DD/MM/YYYY') AS etiqueta, sum(total) AS valor FROM factura
        WHERE fecha >= @desde AND fecha < @fin GROUP BY 1 ORDER BY 2 DESC LIMIT 7
        """, Rango(desde, hasta));

    public static DataTable MenosVendidos(DateTime desde, DateTime hasta) => Db.Tabla("""
        SELECT p.nombre AS etiqueta, coalesce(sum(d.cantidad) FILTER (WHERE f.id IS NOT NULL), 0) AS valor
        FROM producto p LEFT JOIN factura_detalle d ON d.id_producto = p.id LEFT JOIN factura f ON f.id = d.id_factura AND f.fecha >= @desde AND f.fecha < @fin
        WHERE p.activo GROUP BY p.id, p.nombre ORDER BY 2, 1 LIMIT 7
        """, Rango(desde, hasta));

    public sealed class Tablero
    {
        public decimal VentasHoy { get; set; }
        public decimal VentasMes { get; set; }
        public long FacturasHoy { get; set; }
        public decimal PorCobrar { get; set; }
        public long CreditosActivos { get; set; }
    }

    public static Tablero Inicio() => Db.Uno<Tablero>("""
        SELECT coalesce(sum(total) FILTER (WHERE fecha >= CURRENT_DATE), 0) AS ventas_hoy, count(*) FILTER (WHERE fecha >= CURRENT_DATE) AS facturas_hoy,
               coalesce(sum(total) FILTER (WHERE fecha >= date_trunc('month', LOCALTIMESTAMP)), 0) AS ventas_mes,
               coalesce(sum(total) FILTER (WHERE NOT pagado), 0) AS por_cobrar, count(*) FILTER (WHERE NOT pagado) AS creditos_activos FROM factura
        """)!;

    public static DataTable BajoStock(int umbral) => Db.Tabla(
        "SELECT nombre, stock FROM producto WHERE activo AND stock <= @umbral ORDER BY stock, nombre LIMIT 50", new { umbral });
    public static DataTable PorVencer() => Db.Tabla(
        "SELECT nombre, fecha_vencimiento, stock FROM producto WHERE activo AND stock > 0 AND fecha_vencimiento <= CURRENT_DATE + 30 ORDER BY fecha_vencimiento LIMIT 50");
}
