using System.Globalization;
using System.Text;

namespace GyG.Utils;

public static class Formato
{
    /// <summary>Configuración regional de Windows; Excel la usa al abrir un CSV.</summary>
    private static CultureInfo _sistema = CultureInfo.CurrentCulture;

    /// <summary>Córdobas (C$) y formato nicaragüense en toda la aplicación, sin depender de cómo esté Windows.</summary>
    public static void Configurar()
    {
        _sistema = CultureInfo.CurrentCulture;
        var c = (CultureInfo)CultureInfo.GetCultureInfo("es-NI").Clone();
        c.NumberFormat.CurrencySymbol = "C$";
        c.NumberFormat.CurrencyPositivePattern = 0;
        c.NumberFormat.CurrencyNegativePattern = 1;
        c.NumberFormat.CurrencyDecimalSeparator = c.NumberFormat.NumberDecimalSeparator = ".";
        c.NumberFormat.CurrencyGroupSeparator = c.NumberFormat.NumberGroupSeparator = ",";
        c.DateTimeFormat.ShortDatePattern = "dd/MM/yyyy";
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = c;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = c;
    }

    public static string? Nulo(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public static string Csv(IEnumerable<string> encabezados, IEnumerable<IEnumerable<object?>> filas)
    {
        var sep = _sistema.TextInfo.ListSeparator;
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(sep, encabezados.Select(h => Celda(h, sep))));
        foreach (var f in filas) sb.AppendLine(string.Join(sep, f.Select(v => Celda(v, sep))));
        return sb.ToString();
    }

    private static string Celda(object? v, string sep)
    {
        var s = v switch
        {
            null or DBNull => "",
            bool b => b ? "Sí" : "No",
            string t => t.Length > 0 && "=+-@\t\r".Contains(t[0]) ? "'" + t : t,   // evita que Excel ejecute texto como fórmula
            IFormattable f => f.ToString(null, _sistema),
            _ => v.ToString() ?? ""
        };
        return s.Contains(sep) || s.IndexOfAny(['"', '\n', '\r']) >= 0 ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
    }

    public static void GuardarCsv(string ruta, string csv) => File.WriteAllText(ruta, csv, new UTF8Encoding(true));
}
