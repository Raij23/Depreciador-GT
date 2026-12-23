using System.Globalization;
using DepreciacionApp.Services;
using DepreciacionApp.ViewModels;
using Xunit;

namespace DepreciacionApp.Tests;

public class ViewModelYExportacionTests
{
    private sealed class Archivos : IArchivoDialogs
    {
        public Task<Stream?> ElegirExportacionAsync(string nombreSugerido) => Task.FromResult<Stream?>(null);
        public Task<string?> ElegirImportacionAsync() => Task.FromResult<string?>(null);
    }
    private sealed class Memoria : IHistorialRepository
    {
        public string RutaArchivo => "memoria";
        public List<ActivoDepreciable> Activos { get; } = new();
        public bool FallarGuardado { get; set; }
        public Task<List<ActivoDepreciable>> CargarAsync() => Task.FromResult(Activos.ToList());
        public Task GuardarAsync(ActivoDepreciable activo)
        {
            if (FallarGuardado) throw new IOException("Archivo dañado");
            Activos.Add(activo); return Task.CompletedTask;
        }
        public Task<int> ImportarAsync(string origen) => Task.FromResult(0);
        public Task<int> MigrarAsync() => Task.FromResult(0);
    }
    private static MainWindowViewModel Vm(Memoria memoria) => new(
        new CalculoActivoService(new DepreciacionService(), new ContabilidadGuatemalaService()),
        memoria, new CsvExporter(), new Archivos()) { Proveedor = "Proveedor", NumeroFactura = "123" };

    [Fact]
    public async Task CalculoInvalido_LimpiaResultadosYDeshabilitaExportacion()
    {
        var memoria = new Memoria();
        var vm = Vm(memoria);
        await vm.Calcular();
        Assert.True(vm.ExportarCsvCommand.CanExecute(null));
        vm.NombreActivo = "";
        await vm.Calcular();
        Assert.True(vm.EsMensajeError);
        Assert.Empty(vm.Resultados);
        Assert.Empty(vm.PartidaCompraLineas);
        Assert.False(vm.ExportarCsvCommand.CanExecute(null));
        Assert.Single(memoria.Activos);
    }

    [Fact]
    public async Task HistorialYPeriodoSeleccionado_MuestranCalculoConservado()
    {
        var vm = Vm(new Memoria());
        vm.UsarTasaContablePersonalizada = true;
        vm.TasaContablePorcentaje = 50;
        await vm.Calcular();
        vm.ActivoSeleccionado = Assert.Single(vm.Historial);
        vm.PeriodoSeleccionado = vm.Periodos[1];
        Assert.Equal(667, vm.GastoNoDeducibleIsr);
        Assert.Equal(4000, vm.PartidaDepreciacionLineas.Sum(l => l.Debe));
    }

    [Fact]
    public async Task FalloAlGuardar_PermiteExportarSinAfirmarGuardado()
    {
        var vm = Vm(new Memoria { FallarGuardado = true });
        await vm.Calcular();
        Assert.True(vm.EsMensajeError);
        Assert.Contains("no se pudo guardar", vm.MensajeEstado);
        Assert.NotEmpty(vm.Resultados);
        Assert.True(vm.ExportarCsvCommand.CanExecute(null));
        Assert.False(vm.Ocupado);
    }

    [Fact]
    public async Task Csv_CulturaInvariableEscapaTextoYConservaComparacion()
    {
        var anterior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-ES");
            var activo = RegresionCalculoTests.Activo(tasa: .5m);
            activo.Nombre = "=SUM(1,2)\"\nPrueba";
            using var destino = new MemoryStream();
            await new CsvExporter().ExportarAsync(activo, destino);
            var csv = System.Text.Encoding.UTF8.GetString(destino.ToArray());
            Assert.Contains("\"'=SUM(1,2)\"\"\nPrueba\"", csv);
            Assert.Contains(",3333.00,3333.00,6667.00,5000.00,1667.00,416.75", csv);
            Assert.DoesNotContain("3333,00", csv);
        }
        finally { CultureInfo.CurrentCulture = anterior; }
    }

    [Fact]
    public void NombreArchivo_NoContieneSeparadoresNiCaracteresReservados()
    {
        var nombre = CsvExporter.NombreSugerido("../A/B\\C:*?<>|\"\n");
        Assert.DoesNotContain('/', nombre);
        Assert.DoesNotContain('\\', nombre);
        Assert.DoesNotContain(':', nombre);
        Assert.EndsWith(".csv", nombre);
    }

    [Fact]
    public async Task CamposNumericosVacios_MuestranErrorDeValidacion()
    {
        var vm = Vm(new Memoria());
        vm.Costo = null;
        await vm.Calcular();
        Assert.True(vm.EsMensajeError);
        Assert.Contains("monto total", vm.MensajeEstado);

        vm.Costo = 11200m;
        vm.ValorSalvamento = null;
        await vm.Calcular();
        Assert.True(vm.EsMensajeError);
        Assert.Contains("salvamento", vm.MensajeEstado);

        vm.ValorSalvamento = 1000m;
        vm.UsarTasaContablePersonalizada = true;
        vm.TasaContablePorcentaje = null;
        await vm.Calcular();
        Assert.True(vm.EsMensajeError);
        Assert.Contains("tasa contable", vm.MensajeEstado);
    }

    [Fact]
    public void CambiarCategoria_SincronizaTasaContableCuandoNoEsPersonalizada()
    {
        var vm = Vm(new Memoria());
        var edificios = vm.CategoriasActivo.First(c => c.Tipo == TipoActivo.Edificios);
        var herramientas = vm.CategoriasActivo.First(c => c.Tipo == TipoActivo.Herramientas);

        vm.CategoriaSeleccionada = edificios;
        Assert.Equal(5m, vm.TasaContablePorcentaje);

        vm.UsarTasaContablePersonalizada = true;
        vm.TasaContablePorcentaje = 12.5m;
        vm.CategoriaSeleccionada = herramientas;
        Assert.Equal(12.5m, vm.TasaContablePorcentaje);
    }

    [Fact]
    public async Task PeriodoSeleccionado_ExponeConciliacionCompletaYAvisoCero()
    {
        var vm = Vm(new Memoria());
        vm.UsarTasaContablePersonalizada = true;
        vm.TasaContablePorcentaje = 50m;
        await vm.Calcular();

        Assert.Equal(5000m, vm.CuotaContablePeriodo);
        Assert.Equal(3333m, vm.CuotaFiscalDeduciblePeriodo);
        Assert.Equal(833.25m, vm.EscudoFiscalIsr);
        Assert.Equal("", vm.AvisoPeriodoContable);

        vm.PeriodoSeleccionado = vm.Periodos[2];
        Assert.Equal(0m, vm.CuotaContablePeriodo);
        Assert.Equal(0m, vm.CuotaFiscalDeduciblePeriodo);
        Assert.Equal(0m, vm.EscudoFiscalIsr);
        Assert.NotEmpty(vm.AvisoPeriodoContable);
    }

    [Fact]
    public async Task ResultadosVista_TotalesFechaCalendarioYToastFuncionanCorrectamente()
    {
        var vm = Vm(new Memoria());
        vm.FechaAdquisicionCalendario = new DateTime(2025, 1, 1);
        Assert.Equal(new DateTime(2025, 1, 1), vm.FechaAdquisicion?.Date);

        await vm.Calcular();

        Assert.True(vm.TieneResultados);
        Assert.True(vm.ToastVisible);
        Assert.Equal(3, vm.ResultadosVista.Count);
        Assert.Equal(new[] { "2025", "2026", "2027" }, vm.ResultadosVista.Select(f => f.PeriodoCalendario));
        Assert.Equal(9000m, vm.TotalCuotaAnual);
        Assert.Equal(9000m, vm.TotalDepreciacionAcumulada);
        Assert.Equal(1000m, vm.ValorFinalEnLibros);

        vm.CerrarToastCommand.Execute(null);
        Assert.False(vm.ToastVisible);
    }
}
