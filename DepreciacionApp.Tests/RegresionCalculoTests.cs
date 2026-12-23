using DepreciacionApp.Services;
using Xunit;

namespace DepreciacionApp.Tests;

public class RegresionCalculoTests
{
    internal static ActivoDepreciable Activo(TipoActivo tipo = TipoActivo.EquipoComputacion, decimal monto = 11200m,
        decimal salvamento = 1000m, decimal? tasa = null, bool terreno = false)
    {
        var categoria = CatalogoActivos.Obtener(tipo);
        return new CalculoActivoService(new DepreciacionService(), new ContabilidadGuatemalaService()).Calcular(
            new RegistroCompraActivoDto("Activo de prueba", monto, TipoFacturaOrigen.GeneralIVA, categoria.TipoContable,
                IncluyeTerrenoSinDesglosar: terreno, TasaDepreciacionContablePersonalizada: tasa,
                FechaAdquisicion: new DateTime(2025, 1, 1), Proveedor: "Proveedor real", NumeroFactura: "A-123"), tipo, salvamento);
    }

    [Fact]
    public void Centavos_CuotasSaldosYAcumuladosCuadran()
    {
        var tabla = new DepreciacionService().CalcularLineaRecta(100.10m, 0m, TipoActivo.Edificios).ToList();
        Assert.Equal(20, tabla.Count);
        Assert.Equal(100.10m, tabla.Sum(r => r.CuotaAnual));
        Assert.Equal(100.10m, tabla[^1].DepreciacionAcumulada);
        Assert.Equal(0, tabla[^1].ValorEnLibros);
    }

    [Fact]
    public void TodasLasCategorias_ConservanDineroEnCadaPeriodo()
    {
        var servicio = new DepreciacionService();
        foreach (var categoria in CatalogoActivos.Categorias.Where(c => c.Tasa > 0))
        foreach (var costo in new[] { .01m, .05m, 100.10m, 9999.99m, 10000m })
        {
            decimal acumulada = 0, anterior = costo;
            var tabla = servicio.CalcularLineaRecta(costo, 0, categoria.Tipo).ToList();
            foreach (var fila in tabla)
            {
                acumulada += fila.CuotaAnual;
                Assert.Equal(acumulada, fila.DepreciacionAcumulada);
                Assert.Equal(anterior - fila.CuotaAnual, fila.ValorEnLibros);
                Assert.True(fila.ValorEnLibros >= 0);
                anterior = fila.ValorEnLibros;
            }
            Assert.Equal(costo, acumulada);
            Assert.Equal(0, anterior);
        }
    }

    [Fact]
    public void InmuebleConCentavos_PartidaCuadrada()
    {
        var servicio = new ContabilidadGuatemalaService();
        var compra = new RegistroCompraActivoDto("Edificio", 100.05m, TipoFacturaOrigen.Exento,
            TipoActivoGuatemala.Edificios, IncluyeTerrenoSinDesglosar: true);
        var desglose = servicio.CalcularDesgloseIva(compra);
        var partida = servicio.GenerarPartidaCompra(compra, desglose);
        Assert.Equal(100.05m, desglose.ValorEdificioDepreciable + desglose.ValorTerrenoNoDepreciable);
        Assert.True(partida.EsCuadrada);
        Assert.Equal(100.05m, partida.TotalDebe);
    }

    public static TheoryData<TipoActivo, decimal> TasasCompartidas => new()
    {
        { TipoActivo.ArbolesArbustivos, 0.15m },
        { TipoActivo.AnimalesReproduccion, 0.25m }
    };

    [Theory]
    [MemberData(nameof(TasasCompartidas))]
    public void Tasas_CatalogoCompartido(TipoActivo tipo, decimal tasa)
    {
        var activo = Activo(tipo);
        Assert.Equal(tasa, activo.TasaFiscal);
        Assert.Equal(tasa, new ContabilidadGuatemalaService().ObtenerPorcentajeMaximoLegal(activo.Compra!.TipoActivo));
        Assert.All(activo.Periodos, p => Assert.Equal(p.CuotaFiscal, p.CuotaContable));
    }

    [Fact]
    public void Conciliacion_UsaCuotasRealesIncluyendoUltimoPeriodo()
    {
        var activo = Activo(tasa: .50m);
        Assert.Equal(new[] { 3333m, 3333m, 2334m }, activo.Periodos.Select(p => p.CuotaFiscal));
        Assert.Equal(new[] { 5000m, 4000m, 0m }, activo.Periodos.Select(p => p.CuotaContable));
        Assert.Equal(new[] { 1667m, 667m, 0m }, activo.Periodos.Select(p => p.Conciliacion.GastoNoDeducibleAnual));
        Assert.Equal(416.75m, activo.Periodos[0].Conciliacion.ImpuestoIsrAdicionalGastoNoDeducible);
        Assert.Equal(5000m, activo.Periodos[0].PartidaDepreciacion.TotalDebe);
        Assert.Equal(new DateTime(2025, 12, 31), activo.Periodos[0].FechaCierre);
        Assert.All(activo.Periodos, p => Assert.True(p.PartidaDepreciacion.EsCuadrada));
    }

    [Fact]
    public void Salvamento_SeValidaContraEdificioYNoContraTerreno()
    {
        Assert.Throws<ArgumentException>(() => Activo(TipoActivo.Edificios, 11200m, 8000m, terreno: true));
        var activo = Activo(TipoActivo.Edificios, 11200m, 1000m, terreno: true);
        Assert.Equal(10000m, activo.CostoInicial);
        Assert.Equal(7000m, activo.BaseEfectiva);
        Assert.Equal(3000m, activo.Desglose!.ValorTerrenoNoDepreciable);
        Assert.Equal(6000m, activo.TablaDepreciacion.Sum(r => r.CuotaAnual));
    }

    [Fact]
    public void Terrenos_NoGeneranDepreciacion()
    {
        var activo = Activo(TipoActivo.Terrenos, salvamento: 0);
        Assert.Empty(activo.TablaDepreciacion);
        Assert.Empty(activo.Periodos);
        Assert.Equal(0, activo.BaseEfectiva);
        Assert.True(activo.PartidaCompra!.EsCuadrada);
        Assert.Throws<ArgumentException>(() => Activo(TipoActivo.Terrenos, salvamento: 0, tasa: .1m));
    }

    [Fact]
    public void EntradasInvalidas_NoSeAceptanSilenciosamente()
    {
        var dep = new DepreciacionService();
        Assert.Throws<ArgumentException>(() => dep.CalcularConTasa(1.001m, 0, .2m));
        Assert.Throws<ArgumentException>(() => dep.CalcularConTasa(100m, 0, .00001m));
        var servicio = new ContabilidadGuatemalaService();
        Assert.Throws<ArgumentException>(() => servicio.CalcularConciliacionIsr(-1, TipoActivoGuatemala.Edificios));
        Assert.Throws<ArgumentException>(() => servicio.CalcularConciliacionIsr(100, TipoActivoGuatemala.Edificios, 1.1m));
        Assert.Throws<ArgumentException>(() => servicio.CalcularConciliacionIsr(100, TipoActivoGuatemala.Edificios, 0.00001m));
        Assert.Throws<ArgumentException>(() => servicio.GenerarPartidaDepreciacion("A", -1));
        Assert.Throws<ArgumentException>(() => servicio.CalcularDesgloseIva(new("A", 100, (TipoFacturaOrigen)99, TipoActivoGuatemala.Edificios)));

        var partidaCero = servicio.GenerarPartidaDepreciacion("Laptop", 0m, 4);
        Assert.True(partidaCero.EsCuadrada);
        Assert.Contains("Sin depreciación contable", partidaCero.Concepto);
    }
}
