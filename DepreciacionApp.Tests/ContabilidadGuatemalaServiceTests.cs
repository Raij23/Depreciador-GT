using System;
using System.Linq;
using Xunit;
using DepreciacionApp.Services;

namespace DepreciacionApp.Tests;

public class ContabilidadGuatemalaServiceTests
{
    private readonly ContabilidadGuatemalaService _service = new();

    [Fact]
    public void DesgloseIva_RegimenGeneral_SeparaBaseEIvaCorrectamente()
    {
        // Factura de Q 112,000.00 en Régimen General (12%)
        var dto = new RegistroCompraActivoDto(
            NombreActivo: "Vehículo Pickup",
            MontoFacturaTotal: 112000.00m,
            TipoFactura: TipoFacturaOrigen.GeneralIVA,
            TipoActivo: TipoActivoGuatemala.MaquinariaVehiculosHerramientas
        );

        var resultado = _service.CalcularDesgloseIva(dto);

        Assert.Equal(112000.00m, resultado.MontoFacturaTotal);
        Assert.Equal(100000.00m, resultado.BaseCostoDepreciableTotal);
        Assert.Equal(12000.00m, resultado.IvaCreditoFiscal);
        Assert.Equal(0.00m, resultado.IvaCapitalizadoAlCosto);
    }

    [Fact]
    public void DesgloseIva_PequenoContribuyente_CapitalizaTodoAlCosto()
    {
        // Factura de Q 10,000.00 en Régimen de Pequeño Contribuyente (5%)
        var dto = new RegistroCompraActivoDto(
            NombreActivo: "Escritorio Ejecutivo",
            MontoFacturaTotal: 10000.00m,
            TipoFactura: TipoFacturaOrigen.PequenoContribuyente,
            TipoActivo: TipoActivoGuatemala.MobiliarioEquipoOficina
        );

        var resultado = _service.CalcularDesgloseIva(dto);

        Assert.Equal(10000.00m, resultado.MontoFacturaTotal);
        Assert.Equal(10000.00m, resultado.BaseCostoDepreciableTotal);
        Assert.Equal(0.00m, resultado.IvaCreditoFiscal);
    }

    [Fact]
    public void DesgloseIva_EdificioSinDesgloseTerreno_AplicaRegla7030()
    {
        // Compra de inmueble por Q 1,120,000.00 en Régimen General (Base = Q 1,000,000.00)
        var dto = new RegistroCompraActivoDto(
            NombreActivo: "Edificio Oficinas Centrales",
            MontoFacturaTotal: 1120000.00m,
            TipoFactura: TipoFacturaOrigen.GeneralIVA,
            TipoActivo: TipoActivoGuatemala.Edificios,
            IncluyeTerrenoSinDesglosar: true
        );

        var resultado = _service.CalcularDesgloseIva(dto);

        Assert.Equal(1000000.00m, resultado.BaseCostoDepreciableTotal);
        Assert.Equal(700000.00m, resultado.ValorEdificioDepreciable); // 70% Edificio
        Assert.Equal(300000.00m, resultado.ValorTerrenoNoDepreciable); // 30% Terreno
        Assert.Equal(120000.00m, resultado.IvaCreditoFiscal);
    }

    public static TheoryData<TipoActivoGuatemala, decimal> PorcentajesArt28 => new()
    {
        { TipoActivoGuatemala.Edificios, 0.05m },
        { TipoActivoGuatemala.MobiliarioEquipoOficina, 0.20m },
        { TipoActivoGuatemala.MaquinariaVehiculosHerramientas, 0.20m },
        { TipoActivoGuatemala.EquipoComputacion, 0.3333m },
        { TipoActivoGuatemala.HerramientasManteleriaCristaleria, 0.25m },
        { TipoActivoGuatemala.OtrosBienesMuebles, 0.10m },
        { TipoActivoGuatemala.Terrenos, 0.00m }
    };

    [Theory]
    [MemberData(nameof(PorcentajesArt28))]
    public void PorcentajesMaximosLegales_CoincidenConArt28Dto102012(TipoActivoGuatemala tipo, decimal porcentajeEsperado)
    {
        var porcentaje = _service.ObtenerPorcentajeMaximoLegal(tipo);
        Assert.Equal(porcentajeEsperado, porcentaje);
    }

    [Fact]
    public void ConciliacionIsr_TasaMayorALegal_GeneraGastoNoDeducible()
    {
        // Base depreciable Q 100,000. Equipo de computación (Fiscal 33.33% = Q 33,330.00).
        // Si contablemente deprecian al 50% (Q 50,000.00), el exceso Q 16,670.00 es Gasto No Deducible.
        decimal baseDepreciable = 100000.00m;
        var tipo = TipoActivoGuatemala.EquipoComputacion;
        decimal tasaContablePropuesta = 0.50m;

        var conciliacion = _service.CalcularConciliacionIsr(baseDepreciable, tipo, tasaContablePropuesta);

        Assert.Equal(50000.00m, conciliacion.DepreciacionContableAnual);
        Assert.Equal(33330.00m, conciliacion.DepreciacionFiscalDeducibleAnual);
        Assert.Equal(16670.00m, conciliacion.GastoNoDeducibleAnual);
        Assert.Equal(4167.50m, conciliacion.ImpuestoIsrAdicionalGastoNoDeducible); // 25% de Q 16,670.00
    }

    [Fact]
    public void PartidaCompra_RegimenGeneral_PartidaEsCuadrada()
    {
        var dto = new RegistroCompraActivoDto(
            NombreActivo: "Maquinaria Industrial",
            MontoFacturaTotal: 56000.00m,
            TipoFactura: TipoFacturaOrigen.GeneralIVA,
            TipoActivo: TipoActivoGuatemala.MaquinariaVehiculosHerramientas
        );

        var desglose = _service.CalcularDesgloseIva(dto);
        var partida = _service.GenerarPartidaCompra(dto, desglose, 1, "Bancos Industrial");

        Assert.True(partida.EsCuadrada);
        Assert.Equal(56000.00m, partida.TotalDebe);
        Assert.Equal(56000.00m, partida.TotalHaber);
    }

    [Fact]
    public void PartidaDepreciacion_PartidaEsCuadrada()
    {
        var partida = _service.GenerarPartidaDepreciacion("Laptop HP ZBook", 3333.00m, 2);

        Assert.True(partida.EsCuadrada);
        Assert.Equal(3333.00m, partida.TotalDebe);
        Assert.Equal(3333.00m, partida.TotalHaber);
    }
}
