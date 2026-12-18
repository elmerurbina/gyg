using System.Diagnostics;
using GyG.Datos;
using GyG.Entidades;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Shapes;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using Image = System.Drawing.Image;

namespace GyG.Negocio;

/// <summary>
/// Genera los PDF. Siempre se crean desde los datos, con el nombre, logo y textos actuales del negocio,
/// de modo que un cambio en "Mi negocio" se refleja en todos los formatos.
/// </summary>
public static class Documentos
{
    private static readonly MigraDoc.DocumentObjectModel.Color Azul = new(0x12, 0x57, 0xA8), AzulClaro = new(0xE8, 0xF0, 0xFA),
        Verde = new(0x1E, 0x9E, 0x5A), Amarillo = new(0xF9, 0xC2, 0x2E), Gris = new(0x5B, 0x67, 0x75), Blanco = new(255, 255, 255);

    public static byte[] Factura(int id)
    {
        var f = VentasDAO.Obtener(id);
        var n = Marca.Datos;
        var (doc, s) = Crear($"{n.TituloFactura} {(f.EstadoPago == "credito" ? "CRÉDITO" : "CONTADO")}", $"Serie \"{n.SerieFactura}\"   N° {f.Id:D6}");
        DetalleComprobante(s, f);
        Firmas(s, "Entregué conforme", "Recibí conforme");
        Pie(s, n.PieFactura);
        return Render(doc);
    }

    public static byte[] Proforma(int id)
    {
        var f = ProformasDAO.Obtener(id);
        var (doc, s) = Crear("PROFORMA", $"N° {f.Id:D6}");
        DetalleComprobante(s, f);
        Pie(s, "Cotización sujeta a existencias. No es un comprobante de pago.");
        return Render(doc);
    }

    public static byte[] Pedido(int id)
    {
        var (proveedor, fecha, lineas) = PedidosDAO.Obtener(id);
        var (doc, s) = Crear("ORDEN DE PEDIDO", $"N° {id:D6}");
        Datos(s, ("Proveedor", proveedor), ("Fecha", $"{fecha:dd/MM/yyyy HH:mm}"));
        var t = Tabla(s, [("Cant.", 1.8, 2), ("Producto", 10.2, 0), ("Costo unit.", 2.8, 1), ("Total", 3.2, 1)]);
        foreach (var l in lineas) Fila(t, $"{l.Cantidad}", Texto(l), $"{l.PrecioUnitario:C2}", $"{l.Subtotal:C2}");
        Totales(s, ("TOTAL ESTIMADO", lineas.Sum(x => x.Subtotal)));
        Firmas(s, "Autorizado por", "Firma de recepción");
        return Render(doc);
    }

    public static byte[] Planilla(int id)
    {
        var p = PlanillaDAO.Obtener(id);
        var lineas = PlanillaDAO.Lineas(id);
        var (doc, s) = Crear("PLANILLA DE PAGO", $"Del {p.Periodo}" + (p.EsBorrador ? "  (BORRADOR)" : ""), horizontal: true);
        var t = Tabla(s, [("Empleado", 4.6, 0), ("Cargo", 2.8, 0), ("Días", 1.2, 2), ("Ordinario", 2.1, 1), ("H. extra", 1.8, 1), ("Otros", 1.8, 1),
            ("Devengado", 2.2, 1), ("INSS", 1.8, 1), ("IR", 1.8, 1), ("Deduc.", 1.8, 1), ("Neto", 2.2, 1), ("Firma", 2.2, 0)], 7.5);
        foreach (var l in lineas)
            Fila(t, l.Empleado, l.Cargo ?? "", $"{l.Dias:0.##}", $"{l.SalarioOrdinario:N2}", $"{l.PagoHorasExtra:N2}", $"{l.OtrosIngresos:N2}", $"{l.TotalDevengado:N2}",
                $"{l.InssLaboral:N2}", $"{l.Ir:N2}", $"{l.OtrasDeducciones:N2}", $"{l.Neto:N2}", "");
        Fila(t, "TOTALES", "", "", $"{lineas.Sum(x => x.SalarioOrdinario):N2}", $"{lineas.Sum(x => x.PagoHorasExtra):N2}", $"{lineas.Sum(x => x.OtrosIngresos):N2}",
            $"{lineas.Sum(x => x.TotalDevengado):N2}", $"{lineas.Sum(x => x.InssLaboral):N2}", $"{lineas.Sum(x => x.Ir):N2}", $"{lineas.Sum(x => x.OtrasDeducciones):N2}",
            $"{lineas.Sum(x => x.Neto):N2}", "");
        t.Rows[^1].Format.Font.Bold = true;
        t.Rows[^1].Shading.Color = AzulClaro;
        Totales(s, ("Salarios devengados", lineas.Sum(x => x.TotalDevengado)), ("INSS patronal", lineas.Sum(x => x.InssPatronal)), ("INATEC", lineas.Sum(x => x.Inatec)),
            ("COSTO TOTAL DEL PERÍODO", lineas.Sum(x => x.TotalDevengado + x.InssPatronal + x.Inatec)));
        var nota = s.AddParagraph($"Provisiones del período (no incluidas en el costo): vacaciones {lineas.Sum(x => x.Vacaciones):C2}, aguinaldo {lineas.Sum(x => x.Aguinaldo):C2}.");
        nota.Format.Font.Size = 8;
        nota.Format.Font.Color = Gris;
        Firmas(s, "Elaborado por", "Autorizado por");
        return Render(doc);
    }

    /// <summary>Colillas de pago, una página por empleado.</summary>
    public static byte[] Colillas(int id)
    {
        var p = PlanillaDAO.Obtener(id);
        Document? doc = null;
        foreach (var l in PlanillaDAO.Lineas(id))
        {
            var (d, s) = Crear("COLILLA DE PAGO", $"Del {p.Periodo}" + (p.EsBorrador ? "  (BORRADOR)" : ""), doc: doc);
            doc = d;
            Datos(s, ("Empleado", l.Empleado), ("Cargo", l.Cargo ?? "-"), ("Salario mensual", $"{l.SalarioMensual:C2}"), ("Días pagados", $"{l.Dias:0.##}"));
            var t = Tabla(s, [("Concepto", 10, 0), ("Ingresos", 4, 1), ("Deducciones", 4, 1)]);
            Fila(t, "Salario ordinario", $"{l.SalarioOrdinario:C2}", "");
            if (l.PagoHorasExtra > 0) Fila(t, $"Horas extra ({l.HorasExtra:0.##})", $"{l.PagoHorasExtra:C2}", "");
            if (l.OtrosIngresos > 0) Fila(t, "Otros ingresos", $"{l.OtrosIngresos:C2}", "");
            Fila(t, "INSS laboral", "", $"{l.InssLaboral:C2}");
            Fila(t, "IR rentas del trabajo", "", $"{l.Ir:C2}");
            if (l.OtrasDeducciones > 0) Fila(t, "Otras deducciones", "", $"{l.OtrasDeducciones:C2}");
            Totales(s, ("Total devengado", l.TotalDevengado), ("Total deducciones", l.InssLaboral + l.Ir + l.OtrasDeducciones), ("NETO A RECIBIR", l.Neto));
            Firmas(s, "Empleador", "Recibí conforme");
        }
        return Render(doc ?? throw new InvalidOperationException("La planilla no tiene empleados."));
    }

    /// <summary>Guarda el PDF en una carpeta temporal y lo abre con el visor del sistema.</summary>
    public static void Abrir(string nombre, byte[] pdf)
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "NegocioPlus");
        Directory.CreateDirectory(carpeta);
        // Marca de tiempo: el visor puede tener abierta la versión anterior.
        var ruta = Path.Combine(carpeta, $"{nombre}_{DateTime.Now:HHmmssfff}.pdf");
        File.WriteAllBytes(ruta, pdf);
        Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
    }

    // ---------- Piezas comunes ----------
    private static (Document, Section) Crear(string titulo, string subtitulo, bool horizontal = false, Document? doc = null)
    {
        var n = Marca.Datos;
        if (doc is null)
        {
            doc = new Document { Info = { Title = titulo, Author = n.Nombre } };
            var normal = doc.Styles[StyleNames.Normal]!;
            normal.Font.Name = "Segoe UI";
            normal.Font.Size = 9.5;
        }
        var s = doc.AddSection();
        s.PageSetup = doc.DefaultPageSetup.Clone();
        // Medidas explícitas (carta): la copia de DefaultPageSetup ya trae ancho y alto, que tienen prioridad sobre PageFormat.
        s.PageSetup.PageWidth = Unit.FromCentimeter(horizontal ? 27.94 : 21.59);
        s.PageSetup.PageHeight = Unit.FromCentimeter(horizontal ? 21.59 : 27.94);
        s.PageSetup.TopMargin = s.PageSetup.BottomMargin = "1.4cm";
        s.PageSetup.LeftMargin = s.PageSetup.RightMargin = horizontal ? "0.8cm" : "1.8cm";
        double ancho = horizontal ? 26.3 : 18;

        var t = s.AddTable();
        t.AddColumn(Unit.FromCentimeter(3.4));
        t.AddColumn(Unit.FromCentimeter(ancho - 3.4 - 6.2));
        t.AddColumn(Unit.FromCentimeter(6.2));
        var r = t.AddRow();
        r.VerticalAlignment = VerticalAlignment.Center;
        var img = r.Cells[0].AddParagraph().AddImage("base64:" + Convert.ToBase64String(n.Logo ?? Recursos.Bytes("icono.png")));
        img.LockAspectRatio = true;
        var (w, h) = Recursos.Dimensiones(n.Logo ?? Recursos.Bytes("icono.png"));
        if (w > h * 1.4) img.Width = "3cm"; else img.Height = "2.1cm";

        var p = r.Cells[1].AddParagraph(n.Nombre);
        p.Format.Font.Size = 16;
        p.Format.Font.Bold = true;
        p.Format.Font.Color = Azul;
        foreach (var linea in new[] { n.Eslogan, n.Propietario, Etiqueta("RUC: ", n.Ruc), Unir("Tel: ", n.Telefono, n.Email), n.Direccion })
        {
            if (string.IsNullOrWhiteSpace(linea)) continue;
            p = r.Cells[1].AddParagraph(linea);
            p.Format.Font.Size = 8.5;
            p.Format.Font.Color = Gris;
        }
        p = r.Cells[2].AddParagraph(titulo);
        p.Format.Alignment = ParagraphAlignment.Right;
        p.Format.Font.Size = 13;
        p.Format.Font.Bold = true;
        p.Format.Font.Color = Azul;
        p = r.Cells[2].AddParagraph(subtitulo);
        p.Format.Alignment = ParagraphAlignment.Right;

        p = s.AddParagraph();
        p.Format.Font.Size = 2;
        p.Format.SpaceBefore = 4;
        p.Format.SpaceAfter = 8;
        p.Format.Borders.Bottom = new Border { Width = 2, Color = Amarillo };
        return (doc, s);
    }

    private static string? Etiqueta(string e, string? v) => string.IsNullOrWhiteSpace(v) ? null : e + v;
    private static string? Unir(string e, string? a, string? b) =>
        string.Join("  |  ", new[] { Etiqueta(e, a), b }.Where(x => !string.IsNullOrWhiteSpace(x)));
    private static string Texto(LineaComprobante l) => string.IsNullOrWhiteSpace(l.Descripcion) ? l.Producto : $"{l.Producto}\n{l.Descripcion}";

    private static void DetalleComprobante(Section s, Comprobante f)
    {
        Datos(s, ("Cliente", f.Cliente), ("Teléfono", f.Telefono ?? "-"), ("Dirección", f.Ubicacion ?? "-"), ("Fecha", $"{f.Fecha:dd/MM/yyyy HH:mm}"));
        var t = Tabla(s, [("Cant.", 1.5, 2), ("Descripción", 7.5, 0), ("P. unit.", 2.7, 1), ("Desc.", 1.5, 2), ("IVA", 1.5, 2), ("Valor", 3.3, 1)]);
        foreach (var l in f.Lineas)
            Fila(t, $"{l.Cantidad}", Texto(l), $"{l.PrecioUnitario:C2}", $"{l.Descuento:0.##}%", $"{l.Iva:0.##}%", $"{l.Subtotal:C2}");
        var totales = new List<(string, decimal)> { ("Subtotal", f.Subtotal) };
        if (f.Descuento > 0) totales.Add(("Descuento", -f.Descuento));
        if (f.Iva > 0) totales.Add(("IVA", f.Iva));
        totales.Add(("TOTAL", f.Total));
        Totales(s, [.. totales]);
    }

    private static void Datos(Section s, params (string Etiqueta, string Valor)[] datos)
    {
        var t = s.AddTable();
        t.AddColumn("3.5cm");
        t.AddColumn("14.5cm");
        t.Shading.Color = AzulClaro;
        t.TopPadding = t.BottomPadding = 2;
        foreach (var (e, v) in datos)
        {
            var r = t.AddRow();
            r.Cells[0].AddParagraph(e).Format.Font.Bold = true;
            r.Cells[1].AddParagraph(v);
        }
        s.AddParagraph().Format.Font.Size = 5;
    }

    private static Table Tabla(Section s, (string Titulo, double Cm, int Alineacion)[] columnas, double tamano = 9)
    {
        var t = s.AddTable();
        t.Format.Font.Size = tamano;
        t.Borders.Bottom = new Border { Width = 0.5, Color = new MigraDoc.DocumentObjectModel.Color(0xD0, 0xDA, 0xE6) };
        t.TopPadding = t.BottomPadding = 3;
        foreach (var (_, cm, al) in columnas)
            t.AddColumn(Unit.FromCentimeter(cm)).Format.Alignment = al switch { 1 => ParagraphAlignment.Right, 2 => ParagraphAlignment.Center, _ => ParagraphAlignment.Left };
        var h = t.AddRow();
        h.HeadingFormat = true;
        h.Shading.Color = Azul;
        h.Format.Font.Color = Blanco;
        h.Format.Font.Bold = true;
        for (var i = 0; i < columnas.Length; i++) h.Cells[i].AddParagraph(columnas[i].Titulo);
        return t;
    }

    private static void Fila(Table t, params string[] celdas)
    {
        var r = t.AddRow();
        r.VerticalAlignment = VerticalAlignment.Center;
        for (var i = 0; i < celdas.Length; i++) r.Cells[i].AddParagraph(celdas[i]);
    }

    private static void Totales(Section s, params (string Etiqueta, decimal Monto)[] totales)
    {
        s.AddParagraph().Format.Font.Size = 5;
        var t = s.AddTable();
        t.Rows.Alignment = RowAlignment.Right;
        t.AddColumn("5.5cm").Format.Alignment = ParagraphAlignment.Right;
        t.AddColumn("3.5cm").Format.Alignment = ParagraphAlignment.Right;
        t.TopPadding = t.BottomPadding = 2;
        foreach (var (e, m) in totales)
        {
            var r = t.AddRow();
            r.Cells[0].AddParagraph(e);
            r.Cells[1].AddParagraph($"{m:C2}");
        }
        var u = t.Rows[^1];
        u.Shading.Color = Verde;
        u.Format.Font.Color = Blanco;
        u.Format.Font.Bold = true;
        u.Format.Font.Size = 11;
        s.AddParagraph().Format.Font.Size = 5;
    }

    private static void Firmas(Section s, string izquierda, string derecha)
    {
        var t = s.AddTable();
        t.Rows.Alignment = RowAlignment.Center;
        foreach (var cm in new[] { 6, 3, 6 }) t.AddColumn(Unit.FromCentimeter(cm)).Format.Alignment = ParagraphAlignment.Center;
        var r = t.AddRow();
        r.TopPadding = "1.5cm";
        foreach (var (i, texto) in new[] { (0, izquierda), (2, derecha) })
        {
            var p = r.Cells[i].AddParagraph(texto);
            p.Format.Borders.Top = new Border { Width = 0.75, Color = Gris };
            p.Format.Borders.DistanceFromTop = 3;
            p.Format.Font.Size = 8.5;
        }
    }

    private static void Pie(Section s, string texto)
    {
        var p = s.AddParagraph(texto);
        p.Format.SpaceBefore = 18;
        p.Format.Alignment = ParagraphAlignment.Center;
        p.Format.Font.Italic = true;
        p.Format.Font.Color = Gris;
    }

    private static byte[] Render(Document doc)
    {
        var r = new PdfDocumentRenderer { Document = doc };
        r.RenderDocument();
        using var ms = new MemoryStream();
        r.PdfDocument.Save(ms, false);
        return ms.ToArray();
    }
}

/// <summary>Logos e iconos incluidos en el ejecutable.</summary>
public static class Recursos
{
    public static byte[] Bytes(string nombre)
    {
        using var s = typeof(Recursos).Assembly.GetManifestResourceStream(nombre) ?? throw new FileNotFoundException(nombre);
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    public static Image Imagen(byte[] datos)
    {
        using var ms = new MemoryStream(datos);
        using var img = Image.FromStream(ms);
        return new Bitmap(img);     // copia independiente del stream
    }

    public static (int Ancho, int Alto) Dimensiones(byte[] datos)
    {
        using var img = Imagen(datos);
        return (img.Width, img.Height);
    }

    /// <summary>Convierte el archivo elegido a PNG de máximo 600 px: rechaza lo que no sea imagen y limita el tamaño.</summary>
    public static byte[] NormalizarLogo(string ruta)
    {
        if (new FileInfo(ruta).Length > 15 * 1024 * 1024) throw new InvalidOperationException("La imagen es demasiado grande (máximo 15 MB).");
        Image original;
        try { original = Imagen(File.ReadAllBytes(ruta)); }
        catch (ArgumentException) { throw new InvalidOperationException("El archivo no es una imagen válida (use PNG o JPG)."); }
        using (original)
        {
            var k = Math.Min(1.0, 600.0 / Math.Max(original.Width, original.Height));
            using var final = new Bitmap(Math.Max(1, (int)(original.Width * k)), Math.Max(1, (int)(original.Height * k)));
            using (var g = Graphics.FromImage(final))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(original, 0, 0, final.Width, final.Height);
            }
            using var ms = new MemoryStream();
            final.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            return ms.ToArray();
        }
    }
}
