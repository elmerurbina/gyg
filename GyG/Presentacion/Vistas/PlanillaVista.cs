using GyG.Datos;
using GyG.Entidades;
using GyG.Negocio;

namespace GyG.Presentacion.Vistas;

public sealed class PlanillaVista : Vista
{
    private static bool Gestiona => Sesion.Puede(Permisos.PlanillaGestionar);
    private readonly Grilla _planillas = new(("periodo_inicio", "Desde", 11, "dd/MM/yyyy"), ("periodo_fin", "Hasta", 11, "dd/MM/yyyy"), ("frecuencia", "Frecuencia", 11, ""), ("empleados", "Empleados", 10, "N0"),
        ("devengado", "Devengado", 13, "C2"), ("neto", "Neto a pagar", 13, "C2"), ("costo_total", "Costo para el negocio", 17, "C2"), ("estado", "Estado", 10, ""));
    private readonly Grilla _lineas = new(("Empleado", "Empleado", 20, ""), ("Dias", "Días", 6, "0.##"), ("SalarioOrdinario", "Ordinario", 11, "N2"), ("HorasExtra", "H. extra", 8, "0.##"), ("PagoHorasExtra", "Pago H.E.", 10, "N2"),
        ("OtrosIngresos", "Otros ing.", 10, "N2"), ("TotalDevengado", "Devengado", 11, "N2"), ("InssLaboral", "INSS", 9, "N2"), ("Ir", "IR", 9, "N2"), ("OtrasDeducciones", "Otras ded.", 10, "N2"), ("Neto", "Neto", 11, "N2"),
        ("InssPatronal", "INSS pat.", 10, "N2"), ("Inatec", "INATEC", 8, "N2"));
    private readonly Label _detalle = Ui.Etiqueta("", 11f, FontStyle.Bold);

    public PlanillaVista()
    {
        _planillas.Resaltar = r => r.Cells["estado"].Value is "borrador" ? Tema.AmarilloClaro : null;
        _planillas.SelectionChanged += (_, _) => Ui.Intentar(CargarLineas);
        if (Gestiona) _lineas.AlDobleClic(Ajustar);
        var arriba = new Panel { Height = Ui.Px(210) };
        arriba.Controls.Add(_planillas);
        Ui.Apilar(this, Barra(Si(Gestiona, Ui.Boton("Generar planilla", Estilo.Guardar, Generar)), Si(Sesion.Puede(Permisos.PlanillaAprobar), Ui.Boton("Aprobar", Estilo.Primario, Aprobar)),
                Si(Gestiona, Ui.Boton("Eliminar borrador", Estilo.Eliminar, Eliminar)), Ui.Boton("Planilla PDF", Estilo.Neutro, () => Pdf("planilla", Documentos.Planilla)),
                Ui.Boton("Colillas de pago", Estilo.Neutro, () => Pdf("colillas", Documentos.Colillas))),
            arriba, _detalle, Barra(Si(Gestiona, Ui.Boton("Ajustar días, horas extra y bonos", Estilo.Primario, Ajustar)), Ui.Boton("Exportar", Estilo.Neutro, () => Ui.ExportarCsv(_lineas, "planilla"))), _lineas);
    }

    public override void Cargar()
    {
        _planillas.Enlazar(PlanillaDAO.Listar());
        CargarLineas();
    }

    private void CargarLineas()
    {
        if (_planillas.IdActual is not { } id)
        {
            _detalle.Text = "Aún no hay planillas. Use \"Generar planilla\" para calcular la del período.";
            _lineas.DataSource = null;
            return;
        }
        _detalle.Text = $"Detalle del {_planillas.Valor("periodo_inicio"):dd/MM/yyyy} al {_planillas.Valor("periodo_fin"):dd/MM/yyyy} ({_planillas.Valor("estado")})";
        _lineas.Enlazar(PlanillaDAO.Lineas(id));
    }

    private bool Borrador()
    {
        if (_planillas.Valor("estado") is "borrador") return true;
        Ui.Info("Seleccione una planilla en borrador. Las aprobadas no se pueden modificar.");
        return false;
    }

    private void Generar()
    {
        var frecuencia = Marca.Datos.PlanillaFrecuencia;
        var d = new DialogoEdicion("Generar planilla", "Generar");
        d.Nota($"Calcula la planilla {frecuencia} de todos los empleados que trabajaron en el período: salario, INSS, IR, INATEC y provisiones. La frecuencia se cambia en Mi negocio.");
        var f = d.Campo("Fecha del período", Ui.Fecha(DateTime.Today));
        var p = d.Campo("Se generará", Ui.Etiqueta("", estilo: FontStyle.Bold, color: Tema.Azul));
        void Mostrar()
        {
            var (i, n) = CalculoPlanilla.Periodo(f.Value.Date, frecuencia);
            p.Text = $"{i:dd/MM/yyyy} al {n:dd/MM/yyyy}";
        }
        f.ValueChanged += (_, _) => Mostrar();
        Mostrar();
        d.Guardar = () => PlanillaService.Generar(f.Value.Date);
        if (d.Mostrar(this)) Recargar();
    }

    private void Ajustar()
    {
        if (!Borrador() || _lineas.Actual<LineaPlanilla>() is not { } l) return;
        DialogoEdicion? d = null;
        if (Ui.Intentar(() => d = Dialogo(l, $"{_planillas.Valor("frecuencia")}", _lineas.Rows.Count)) && d!.Mostrar(this)) Recargar();
    }

    internal static DialogoEdicion Dialogo(LineaPlanilla l, string frecuencia, int empleados)
    {
        var p = PlanillaService.Parametros(frecuencia, empleados);
        var d = new DialogoEdicion(l.Empleado);
        var dias = d.Campo($"Días pagados (de {p.DiasPeriodo})", Ui.Numero(l.Dias, 2, p.DiasPeriodo));
        var horas = d.Campo("Horas extra", Ui.Numero(l.HorasExtra, 2, 400));
        var otros = d.Campo("Otros ingresos", Ui.Numero(l.OtrosIngresos));
        var ded = d.Campo("Otras deducciones", Ui.Numero(l.OtrasDeducciones));
        var neto = d.Campo("Neto a recibir", Ui.Etiqueta("", 11f, FontStyle.Bold, Tema.Verde));
        d.Nota("Otros ingresos: comisiones, bonos o incentivos (pagan INSS e IR). Otras deducciones: préstamos, adelantos, embargos.");
        LineaPlanilla Nueva()
        {
            var n = new LineaPlanilla { Id = l.Id, Empleado = l.Empleado, SalarioMensual = l.SalarioMensual, Dias = dias.Value, HorasExtra = horas.Value, OtrosIngresos = otros.Value, OtrasDeducciones = ded.Value };
            CalculoPlanilla.Calcular(n, p);
            return n;
        }
        void Calcular()
        {
            try { neto.Text = $"{Nueva().Neto:C2}"; }
            catch (InvalidOperationException) { neto.Text = "Deducciones mayores al salario"; }
        }
        foreach (var n in new[] { dias, horas, otros, ded }) n.ValueChanged += (_, _) => Calcular();
        Calcular();
        d.Guardar = () => PlanillaDAO.ActualizarLinea(Nueva());
        return d;
    }

    private void Aprobar()
    {
        if (!Borrador() || _planillas.IdActual is not { } id) return;
        if (Ui.Preguntar($"¿Aprobar la planilla por {_planillas.Valor("neto"):C2} netos?\nSe registrará un costo de {_planillas.Valor("costo_total"):C2} y ya no podrá modificarse.") && Ui.Intentar(() => PlanillaDAO.Aprobar(id))) Recargar();
    }

    private void Eliminar()
    {
        if (!Borrador() || _planillas.IdActual is not { } id) return;
        if (Ui.Preguntar("¿Eliminar este borrador? Podrá generarlo de nuevo.") && Ui.Intentar(() => PlanillaDAO.Eliminar(id))) Recargar();
    }

    private void Pdf(string nombre, Func<int, byte[]> crear)
    {
        if (Seleccionado(_planillas) is { } id) Ui.Intentar(() => Documentos.Abrir($"{nombre}_{id}", crear(id)));
    }
}
