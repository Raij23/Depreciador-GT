using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DepreciacionApp.Services;

namespace DepreciacionApp.ViewModels;

public record RegimenIvaInfo(TipoFacturaOrigen Tipo, string Nombre)
{
    public override string ToString() => Nombre;
}

public record FilaDepreciacionVista(
    int Anio,
    string PeriodoCalendario,
    decimal CuotaAnual,
    decimal DepreciacionAcumulada,
    decimal ValorEnLibros);

public partial class MainWindowViewModel : ObservableObject
{
    private readonly ICalculoActivoService _calculo;
    private readonly IHistorialRepository _repositorio;
    private readonly ICsvExporter _exportador;
    private readonly IArchivoDialogs _archivos;
    private ActivoDepreciable? _activoMostrado;
    private CancellationTokenSource? _toastCts;

    public MainWindowViewModel(ICalculoActivoService calculo, IHistorialRepository historial, ICsvExporter exportador, IArchivoDialogs archivos)
    {
        _calculo = calculo; _repositorio = historial; _exportador = exportador; _archivos = archivos;
        _categoriaSeleccionada = CategoriasActivo.First(c => c.Tipo == TipoActivo.EquipoComputacion);
        _regimenIvaSeleccionado = RegimenesIva[0];
    }

    public IReadOnlyList<CategoriaActivoInfo> CategoriasActivo => CatalogoActivos.Categorias;
    public IReadOnlyList<RegimenIvaInfo> RegimenesIva { get; } = new[]
    {
        new RegimenIvaInfo(TipoFacturaOrigen.GeneralIVA, "General (12% IVA incluido)"),
        new RegimenIvaInfo(TipoFacturaOrigen.PequenoContribuyente, "Pequeño contribuyente (sin crédito IVA)"),
        new RegimenIvaInfo(TipoFacturaOrigen.Exento, "Exenta / sin IVA")
    };
    public string RutaHistorial => _repositorio.RutaArchivo;
    [ObservableProperty] private string _nombreActivo = "Equipo de cómputo principal";
    [ObservableProperty] private string _numeroFactura = "";
    [ObservableProperty] private string _proveedor = "";
    [ObservableProperty] private DateTimeOffset? _fechaAdquisicion = DateTimeOffset.Now;
    [ObservableProperty] private decimal? _costo = 11200m;
    [ObservableProperty] private decimal? _valorSalvamento = 1000m;
    [ObservableProperty] private CategoriaActivoInfo _categoriaSeleccionada;
    [ObservableProperty] private RegimenIvaInfo _regimenIvaSeleccionado;
    [ObservableProperty] private bool _incluyeTerrenoSinDesglosar;
    [ObservableProperty] private bool _ivaNoAcreditableCapitalizable;
    [ObservableProperty] private bool _usarTasaContablePersonalizada;
    [ObservableProperty] private decimal? _tasaContablePorcentaje = 33.33m;
    [ObservableProperty] private decimal _baseCostoDepreciableNeta;
    [ObservableProperty] private decimal _baseEfectiva;
    [ObservableProperty] private decimal _valorTerreno;
    [ObservableProperty] private decimal _ivaCreditoFiscalCalculado;
    [ObservableProperty] private int _vidaUtilAnios;
    [ObservableProperty] private decimal _cuotaAnualEstimada;
    [ObservableProperty] private decimal _cuotaContablePeriodo;
    [ObservableProperty] private decimal _cuotaFiscalDeduciblePeriodo;
    [ObservableProperty] private decimal _gastoNoDeducibleIsr;
    [ObservableProperty] private decimal _isradicionalGastoNoDeducible;
    [ObservableProperty] private decimal _escudoFiscalIsr;
    [ObservableProperty] private string _avisoPeriodoContable = "";
    [ObservableProperty] private string _subtituloBaseDepreciable = "Base neta del bien";
    [ObservableProperty] private string _subtituloIvaCredito = "Crédito fiscal aplicable";
    [ObservableProperty] private string _subtituloVidaUtil = "Tasa legal anual";
    [ObservableProperty] private string _subtituloCuotaAnual = "Cuota inicial fiscal";
    [ObservableProperty] private decimal _totalCuotaAnual;
    [ObservableProperty] private decimal _totalDepreciacionAcumulada;
    [ObservableProperty] private decimal _valorFinalEnLibros;
    [ObservableProperty] private bool _tieneResultados;
    [ObservableProperty] private bool _toastVisible;
    [ObservableProperty] private string _conceptoPartidaCompra = "";
    [ObservableProperty] private string _conceptoPartidaDepreciacion = "";
    [ObservableProperty] private string _mensajeEstado = "";
    [ObservableProperty] private bool _esMensajeError;
    [ObservableProperty] private string _resultadoDescripcion = "Sin cálculo seleccionado";
    [ObservableProperty] private string _avisoDatos = "";
    [ObservableProperty] private ObservableCollection<DepreciacionRegistro> _resultados = new();
    [ObservableProperty] private ObservableCollection<FilaDepreciacionVista> _resultadosVista = new();
    [ObservableProperty] private ObservableCollection<AsientoLinea> _partidaCompraLineas = new();
    [ObservableProperty] private ObservableCollection<AsientoLinea> _partidaDepreciacionLineas = new();
    [ObservableProperty] private ObservableCollection<ActivoDepreciable> _historial = new();
    [ObservableProperty] private ActivoDepreciable? _activoSeleccionado;
    [ObservableProperty] private ObservableCollection<PeriodoContable> _periodos = new();
    [ObservableProperty] private PeriodoContable? _periodoSeleccionado;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CalcularCommand))]
    [NotifyCanExecuteChangedFor(nameof(CargarHistorialCommand))]
    [NotifyCanExecuteChangedFor(nameof(ImportarHistorialCommand))]
    [NotifyCanExecuteChangedFor(nameof(MigrarHistorialCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportarCsvCommand))]
    private bool _ocupado;

    public bool EsEdificio => CategoriaSeleccionada?.Tipo == TipoActivo.Edificios;
    public bool EsIvaGeneral => RegimenIvaSeleccionado?.Tipo == TipoFacturaOrigen.GeneralIVA;

    public DateTime? FechaAdquisicionCalendario
    {
        get => FechaAdquisicion?.Date;
        set
        {
            DateTimeOffset? nueva = value.HasValue ? new DateTimeOffset(value.Value.Date) : null;
            if (FechaAdquisicion != nueva)
                FechaAdquisicion = nueva;
        }
    }

    partial void OnFechaAdquisicionChanged(DateTimeOffset? value) => OnPropertyChanged(nameof(FechaAdquisicionCalendario));
    partial void OnCategoriaSeleccionadaChanged(CategoriaActivoInfo value)
    {
        OnPropertyChanged(nameof(EsEdificio));
        if (!EsEdificio) IncluyeTerrenoSinDesglosar = false;
        if (!UsarTasaContablePersonalizada)
            TasaContablePorcentaje = Math.Round(value.Tasa * 100m, 2, MidpointRounding.AwayFromZero);
        if (value.Tipo == TipoActivo.Terrenos) { ValorSalvamento = 0m; UsarTasaContablePersonalizada = false; }
    }
    partial void OnRegimenIvaSeleccionadoChanged(RegimenIvaInfo value)
    {
        OnPropertyChanged(nameof(EsIvaGeneral));
        if (!EsIvaGeneral) IvaNoAcreditableCapitalizable = false;
    }
    partial void OnActivoSeleccionadoChanged(ActivoDepreciable? value) { if (value is not null) Mostrar(value); }
    partial void OnPeriodoSeleccionadoChanged(PeriodoContable? value)
    {
        CuotaContablePeriodo = value?.Conciliacion.DepreciacionContableAnual ?? 0;
        CuotaFiscalDeduciblePeriodo = value?.Conciliacion.DepreciacionFiscalDeducibleAnual ?? 0;
        GastoNoDeducibleIsr = value?.Conciliacion.GastoNoDeducibleAnual ?? 0;
        IsradicionalGastoNoDeducible = value?.Conciliacion.ImpuestoIsrAdicionalGastoNoDeducible ?? 0;
        EscudoFiscalIsr = value?.Conciliacion.EscudoFiscalIsrAnual ?? 0;
        AvisoPeriodoContable = value is not null && value.CuotaContable == 0m
            ? "Este período no tiene depreciación contable (el activo ya completó su depreciación contable)."
            : "";
        PartidaDepreciacionLineas = new(value?.PartidaDepreciacion.Lineas ?? new());
        ConceptoPartidaDepreciacion = value is null ? "" : $"{value.FechaCierre:yyyy-MM-dd} · {value.PartidaDepreciacion.Concepto}";
    }
    private bool Disponible() => !Ocupado;
    private bool PuedeExportar() => !Ocupado && _activoMostrado?.TablaDepreciacion.Count > 0;

    private void Mostrar(ActivoDepreciable? activo)
    {
        _activoMostrado = activo;
        ResultadoDescripcion = activo is null ? "Sin cálculo seleccionado" : $"{activo.Nombre} · cálculo del {activo.FechaCalculo:yyyy-MM-dd HH:mm}";
        AvisoDatos = activo?.DatosIncompletos == true ? "Importado: faltan datos originales. Se conserva la tabla sin recalcular; no hay conciliación verificable." : "";
        Resultados = new(activo?.TablaDepreciacion ?? new());
        ResultadosVista = new(ConstruirFilasVista(activo));
        TieneResultados = Resultados.Count > 0;
        TotalCuotaAnual = Resultados.Sum(r => r.CuotaAnual);
        TotalDepreciacionAcumulada = Resultados.LastOrDefault()?.DepreciacionAcumulada ?? 0m;
        ValorFinalEnLibros = Resultados.LastOrDefault()?.ValorEnLibros ?? 0m;

        BaseCostoDepreciableNeta = activo?.CostoInicial ?? 0;
        BaseEfectiva = activo?.BaseEfectiva ?? 0;
        ValorTerreno = activo?.Desglose?.ValorTerrenoNoDepreciable ?? 0;
        IvaCreditoFiscalCalculado = activo?.Desglose?.IvaCreditoFiscal ?? 0;
        VidaUtilAnios = Resultados.Count;
        CuotaAnualEstimada = Resultados.FirstOrDefault()?.CuotaAnual ?? 0;

        ActualizarSubtitulosKpi(activo);

        PartidaCompraLineas = new(activo?.PartidaCompra?.Lineas ?? new());
        ConceptoPartidaCompra = activo?.PartidaCompra?.Concepto ?? "";
        Periodos = new(activo?.Periodos ?? new());
        PeriodoSeleccionado = Periodos.FirstOrDefault();
        OnPeriodoSeleccionadoChanged(PeriodoSeleccionado);
        ExportarCsvCommand.NotifyCanExecuteChanged();
    }

    private static List<FilaDepreciacionVista> ConstruirFilasVista(ActivoDepreciable? activo)
    {
        if (activo is null || activo.TablaDepreciacion.Count == 0) return new();
        var filas = new List<FilaDepreciacionVista>(activo.TablaDepreciacion.Count);
        for (int i = 0; i < activo.TablaDepreciacion.Count; i++)
        {
            var r = activo.TablaDepreciacion[i];
            string periodo = activo.Periodos.ElementAtOrDefault(i)?.FechaCierre.Year.ToString()
                ?? activo.Compra?.FechaAdquisicion?.Date.AddYears(i + 1).AddDays(-1).Year.ToString()
                ?? "—";
            filas.Add(new FilaDepreciacionVista(r.Anio, periodo, r.CuotaAnual, r.DepreciacionAcumulada, r.ValorEnLibros));
        }
        return filas;
    }

    private void ActualizarSubtitulosKpi(ActivoDepreciable? activo)
    {
        if (activo is null)
        {
            SubtituloBaseDepreciable = "Base neta del bien";
            SubtituloIvaCredito = "Crédito fiscal aplicable";
            SubtituloVidaUtil = "Tasa legal anual";
            SubtituloCuotaAnual = "Cuota inicial fiscal";
            return;
        }

        SubtituloBaseDepreciable = activo.Desglose?.ValorTerrenoNoDepreciable > 0
            ? (activo.Tipo == TipoActivo.Terrenos ? "Terreno no depreciable" : "Construcción (70% neto)")
            : (activo.DatosIncompletos ? "Registro importado" : "Base neta depreciable");

        SubtituloIvaCredito = activo.Desglose is null
            ? "Sin desglose de IVA"
            : activo.Desglose.IvaCreditoFiscal > 0
                ? "12% IVA acreditable"
                : activo.Desglose.IvaCapitalizadoAlCosto > 0
                    ? $"Capitalizado: Q {activo.Desglose.IvaCapitalizadoAlCosto:N2}"
                    : "Sin crédito fiscal";

        SubtituloVidaUtil = activo.TasaFiscal > 0
            ? $"Tasa fiscal: {activo.TasaFiscal * 100m:0.##}% anual"
            : (activo.DatosIncompletos ? "Tasa original desconocida" : "No depreciable (0%)");

        SubtituloCuotaAnual = activo.TasaContable > 0 && activo.TasaContable != activo.TasaFiscal
            ? $"Contable: {activo.TasaContable * 100m:0.##}% anual"
            : (activo.TablaDepreciacion.Count > 0 ? $"Salvamento: Q {activo.ValorSalvamento:N2}" : "Sin cuotas proyectadas");
    }

    private void Estado(string mensaje, bool error = false)
    {
        MensajeEstado = mensaje;
        EsMensajeError = error;
        _toastCts?.Cancel();
        if (string.IsNullOrWhiteSpace(mensaje))
        {
            ToastVisible = false;
            return;
        }

        ToastVisible = true;
        var cts = new CancellationTokenSource();
        _toastCts = cts;
        _ = OcultarToastTrasRetardoAsync(cts.Token, error ? 6000 : 3500);
    }

    private async Task OcultarToastTrasRetardoAsync(CancellationToken ct, int milisegundos)
    {
        try
        {
            await Task.Delay(milisegundos, ct);
            if (!ct.IsCancellationRequested) ToastVisible = false;
        }
        catch (TaskCanceledException) { }
    }

    [RelayCommand]
    private void CerrarToast()
    {
        _toastCts?.Cancel();
        ToastVisible = false;
    }

    [RelayCommand(CanExecute = nameof(Disponible))]
    public async Task Calcular()
    {
        Ocupado = true;
        ActivoSeleccionado = null;
        Mostrar(null);
        try
        {
            if (Costo is null) throw new ArgumentException("Ingrese el monto total de la factura.");
            if (ValorSalvamento is null) throw new ArgumentException("Ingrese el valor de salvamento (puede ser 0).");
            if (UsarTasaContablePersonalizada && TasaContablePorcentaje is null)
                throw new ArgumentException("Ingrese la tasa contable personalizada.");

            var compra = new RegistroCompraActivoDto(NombreActivo, Costo.Value, RegimenIvaSeleccionado.Tipo,
                CategoriaSeleccionada.TipoContable, IncluyeTerrenoSinDesglosar, IvaNoAcreditableCapitalizable,
                UsarTasaContablePersonalizada ? TasaContablePorcentaje!.Value / 100m : null,
                FechaAdquisicion?.Date, Proveedor, NumeroFactura);
            var activo = _calculo.Calcular(compra, CategoriaSeleccionada.Tipo, ValorSalvamento.Value);
            Mostrar(activo);
            try
            {
                await _repositorio.GuardarAsync(activo);
                Historial = new(await _repositorio.CargarAsync());
                Estado("Cálculo realizado y guardado. Seleccione un período para consultar su partida y conciliación.");
            }
            catch (Exception ex) { Estado($"Cálculo disponible, pero no se pudo guardar: {ex.Message}", true); }
        }
        catch (Exception ex) { Estado(ex.Message, true); }
        finally { Ocupado = false; }
    }

    [RelayCommand(CanExecute = nameof(Disponible))]
    public async Task CargarHistorial()
    {
        Ocupado = true;
        try { Historial = new(await _repositorio.CargarAsync()); Estado($"Historial: {Historial.Count} cálculos."); }
        catch (Exception ex) { Estado(ex.Message, true); }
        finally { Ocupado = false; }
    }

    [RelayCommand(CanExecute = nameof(Disponible))]
    public async Task ImportarHistorial()
    {
        Ocupado = true;
        try
        {
            var origen = await _archivos.ElegirImportacionAsync();
            if (origen is null) return;
            int cantidad = await _repositorio.ImportarAsync(origen);
            Historial = new(await _repositorio.CargarAsync());
            Estado($"Se importaron {cantidad} cálculos. El archivo original y su copia de respaldo se conservaron.");
        }
        catch (Exception ex) { Estado(ex.Message, true); }
        finally { Ocupado = false; }
    }

    [RelayCommand(CanExecute = nameof(Disponible))]
    public async Task MigrarHistorial()
    {
        Ocupado = true;
        try
        {
            int cantidad = await _repositorio.MigrarAsync();
            Historial = new(await _repositorio.CargarAsync());
            Estado($"Se migraron {cantidad} cálculos con respaldo del archivo original.");
        }
        catch (Exception ex) { Estado(ex.Message, true); }
        finally { Ocupado = false; }
    }

    [RelayCommand(CanExecute = nameof(PuedeExportar))]
    public async Task ExportarCsv()
    {
        var activo = _activoMostrado;
        if (activo is null || activo.TablaDepreciacion.Count == 0) return;
        Ocupado = true;
        try
        {
            await using var destino = await _archivos.ElegirExportacionAsync(CsvExporter.NombreSugerido(activo.Nombre));
            if (destino is null) return;
            await _exportador.ExportarAsync(activo, destino);
            Estado($"CSV de «{activo.Nombre}» exportado.");
        }
        catch (Exception ex) { Estado($"No se pudo exportar: {ex.Message}", true); }
        finally { Ocupado = false; }
    }
}
