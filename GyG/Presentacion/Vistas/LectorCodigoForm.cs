using System.Text.Json;
using AForge.Video.DirectShow;
using GyG.Utils;
using ZXing.Windows.Compatibility;

namespace GyG.Presentacion.Vistas;

/// <summary>Lee un código de barras con la cámara, o escrito / con lector USB.</summary>
public sealed class LectorCodigoForm : Form
{
    private readonly PictureBox _imagen = new() { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Tema.AzulOscuro };
    private readonly ComboBox _camaras;
    private readonly TextBox _codigo = Ui.Texto(pista: "Escriba o use el lector USB", maximo: 60, ancho: 250);
    private readonly Label _estado = Ui.Etiqueta("Elija una cámara o escriba el código.", color: Tema.TextoSuave);
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 250 };
    private readonly BarcodeReader _lector = new() { AutoRotate = true };
    private readonly List<FilterInfo> _dispositivos = [];
    private VideoCaptureDevice? _video;
    private volatile bool _ocupado;

    public string? Codigo { get; private set; }

    public LectorCodigoForm()
    {
        Ui.Preparar(this, "Leer código de barras", 560, 480);
        try { _dispositivos.AddRange(new FilterInfoCollection(FilterCategory.VideoInputDevice).Cast<FilterInfo>()); }
        catch (ApplicationException) { /* AForge lanza esto cuando no hay ninguna cámara */ }
        _camaras = Ui.Combo(_dispositivos.Select(d => d.Name), ancho: 250);
        var iniciar = Ui.Boton("Usar cámara", Estilo.Primario, () => Ui.Intentar(Iniciar));
        iniciar.Enabled = _camaras.Enabled = _dispositivos.Count > 0;
        if (_dispositivos.Count == 0) _estado.Text = "No se encontró ninguna cámara. Escriba el código o use un lector USB.";
        var aceptar = Ui.Boton("Aceptar", Estilo.Guardar, () => Terminar(_codigo.Text));
        AcceptButton = aceptar;
        Ui.Apilar(this, Ui.Fila(_codigo, aceptar), Ui.Fila(_camaras, iniciar), _estado, _imagen);
        _timer.Tick += (_, _) => Decodificar();
        Shown += (_, _) => _codigo.Focus();
        FormClosing += (_, _) => Detener();
    }

    private void Iniciar()
    {
        Detener();
        _ocupado = false;
        _video = new VideoCaptureDevice(_dispositivos[_camaras.SelectedIndex].MonikerString);
        _video.NewFrame += (_, e) =>
        {
            if (_ocupado) return;       // la interfaz aún no mostró el cuadro anterior
            _ocupado = true;
            var cuadro = (Bitmap)e.Frame.Clone();
            try
            {
                BeginInvoke(() =>
                {
                    var anterior = _imagen.Image;
                    _imagen.Image = cuadro;
                    anterior?.Dispose();
                    _ocupado = false;
                });
            }
            catch (InvalidOperationException) { cuadro.Dispose(); }   // la ventana ya se cerró
        };
        _video.Start();
        _timer.Start();
        _estado.Text = "Acerque el código de barras a la cámara...";
    }

    private void Decodificar()
    {
        if (_imagen.Image is Bitmap b && _lector.Decode(b) is { } r) Terminar(r.Text);
    }

    private void Terminar(string codigo)
    {
        if (Formato.Nulo(codigo) is not { } c) return;
        Codigo = c;
        DialogResult = DialogResult.OK;
    }

    private void Detener()
    {
        _timer.Stop();
        _video?.SignalToStop();     // sin esperar: WaitForStop bloquearía la interfaz
        _video = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Detener();
            _timer.Dispose();
            _imagen.Image?.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>Sugiere nombre y descripción desde OpenFoodFacts. Solo se envía el código de barras.</summary>
public static class CatalogoExterno
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(6) };
    static CatalogoExterno() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("NegocioPlus/2.0");

    public static async Task<(string? Nombre, string? Descripcion)> Buscar(string codigo)
    {
        if (codigo.Length is < 8 or > 14 || !codigo.All(char.IsAsciiDigit)) return default;
        try
        {
            using var j = JsonDocument.Parse(await Http.GetStringAsync($"https://world.openfoodfacts.org/api/v2/product/{codigo}.json?fields=product_name,brands,quantity"));
            if (!j.RootElement.TryGetProperty("product", out var p)) return default;
            string? Leer(string n) => p.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? Formato.Nulo(v.GetString()) : null;
            return (Leer("product_name"), Formato.Nulo($"{Leer("brands")} {Leer("quantity")}"));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            return default;     // sin internet o producto desconocido: se llena a mano
        }
    }
}
