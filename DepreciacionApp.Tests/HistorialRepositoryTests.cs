using System.Text.Json;
using DepreciacionApp.Services;
using Xunit;

namespace DepreciacionApp.Tests;

public sealed class HistorialRepositoryTests : IDisposable
{
    private readonly string _directorio = Path.Combine(Path.GetTempPath(), "depreciacion-test-" + Guid.NewGuid());
    private string Ruta => Path.Combine(_directorio, "historial.json");
    public HistorialRepositoryTests() => Directory.CreateDirectory(_directorio);
    public void Dispose() => Directory.Delete(_directorio, recursive: true);

    [Fact]
    public async Task GuardarYLeer_PreservaTodosLosDatosYRespaldo()
    {
        var repo = new HistorialRepository(Ruta);
        var activo = RegresionCalculoTests.Activo(TipoActivo.Edificios, terreno: true, tasa: .10m);
        await repo.GuardarAsync(activo);
        string original = await File.ReadAllTextAsync(Ruta);
        await repo.GuardarAsync(RegresionCalculoTests.Activo());
        Assert.Equal(original, await File.ReadAllTextAsync(Ruta + ".bak"));
        var recuperado = (await repo.CargarAsync())[0];
        Assert.Equal(activo.Compra, recuperado.Compra);
        Assert.Equal(activo.Desglose, recuperado.Desglose);
        Assert.Equal(activo.TasaContable, recuperado.TasaContable);
        Assert.Equal(activo.BaseEfectiva, recuperado.BaseEfectiva);
        Assert.Equal(activo.Periodos.Count, recuperado.Periodos.Count);
        Assert.Equal(activo.Periodos[^1].Conciliacion, recuperado.Periodos[^1].Conciliacion);
        Assert.True(recuperado.PartidaCompra!.EsCuadrada);
        Assert.Empty(Directory.GetFiles(_directorio, "*.tmp"));
    }

    [Theory]
    [InlineData("{roto")]
    [InlineData("null")]
    [InlineData("{\"Version\":99,\"Activos\":[]}")]
    [InlineData("{\"Version\":2,\"Activos\":null}")]
    [InlineData("{\"Version\":2,\"Activos\":[{}]}")]
    [InlineData("[{\"Anio\":1}]")]
    public async Task HistorialInvalido_NoSeSobrescribe(string texto)
    {
        await File.WriteAllTextAsync(Ruta, texto);
        var repo = new HistorialRepository(Ruta);
        await Assert.ThrowsAsync<InvalidDataException>(() => repo.GuardarAsync(RegresionCalculoTests.Activo()));
        Assert.Equal(texto, await File.ReadAllTextAsync(Ruta));
    }

    [Fact]
    public async Task EscritoresConcurrentes_NoPierdenActivos()
    {
        var activos = Enumerable.Range(0, 12).Select(_ => RegresionCalculoTests.Activo()).ToList();
        await Task.WhenAll(activos.Select(a => new HistorialRepository(Ruta).GuardarAsync(a)));
        var leidos = await new HistorialRepository(Ruta).CargarAsync();
        Assert.Equal(activos.Select(a => a.Id).Order(), leidos.Select(a => a.Id).Order());
    }

    [Fact]
    public async Task MigrarTablaAntigua_ConservaFilasYNoInventaCategoria()
    {
        const string original = "[{\"Anio\":1,\"CuotaAnual\":20,\"DepreciacionAcumulada\":20,\"ValorEnLibros\":80}]";
        await File.WriteAllTextAsync(Ruta, original);
        var repo = new HistorialRepository(Ruta);
        await Assert.ThrowsAsync<InvalidDataException>(() => repo.CargarAsync());
        Assert.Equal(1, await repo.MigrarAsync());
        var activo = Assert.Single(await repo.CargarAsync());
        Assert.Null(activo.Tipo);
        Assert.True(activo.DatosIncompletos);
        Assert.Equal(100, activo.CostoInicial);
        Assert.Equal(20, Assert.Single(activo.TablaDepreciacion).CuotaAnual);
        Assert.Equal(original, await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(_directorio, "*.migracion-*.bak"))));
        Assert.Equal(original, await File.ReadAllTextAsync(Ruta + ".bak"));
    }

    [Fact]
    public async Task ImportarActivosAntiguos_ConservaOrigenYEvitaDuplicados()
    {
        var activo = RegresionCalculoTests.Activo();
        string origen = Path.Combine(_directorio, "viejo.json");
        var texto = JsonSerializer.Serialize(new List<ActivoDepreciable> { activo }, AppJsonSerializerContext.Default.ListActivoDepreciable);
        await File.WriteAllTextAsync(origen, texto);
        var repo = new HistorialRepository(Ruta);
        Assert.Equal(1, await repo.ImportarAsync(origen));
        Assert.Equal(0, await repo.ImportarAsync(origen));
        Assert.Equal(texto, await File.ReadAllTextAsync(origen));
        Assert.True(Assert.Single(await repo.CargarAsync()).DatosIncompletos);
    }

    [Fact]
    public async Task MigracionInvalida_NoModificaArchivo()
    {
        const string original = "[{\"Nombre\":\"Activo sin importes\"}]";
        await File.WriteAllTextAsync(Ruta, original);
        await Assert.ThrowsAsync<InvalidDataException>(() => new HistorialRepository(Ruta).MigrarAsync());
        Assert.Equal(original, await File.ReadAllTextAsync(Ruta));
    }

    [Fact]
    public async Task BloqueoOcupado_RetornaMensajeClaro()
    {
        using var bloqueoExterno = new FileStream(Ruta + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var repo = new HistorialRepository(Ruta, TimeSpan.FromMilliseconds(150));
        var ex = await Assert.ThrowsAsync<IOException>(() => repo.CargarAsync());
        Assert.Contains("en uso por otra instancia", ex.Message);
    }
}
