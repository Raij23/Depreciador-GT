using System;
using System.Linq;
using Xunit;
using DepreciacionApp.Services;

namespace DepreciacionApp.Tests;

public class DepreciacionServiceTests
{
    private readonly DepreciacionService _service = new();

    public static TheoryData<TipoActivo, decimal> PorcentajesLey => new()
    {
        { TipoActivo.Edificios, 0.05m },
        { TipoActivo.ArbolesArbustivos, 0.15m },
        { TipoActivo.InstalacionesMaquinariaVehiculosMobiliario, 0.20m },
        { TipoActivo.EquipoComputacion, 0.3333m },
        { TipoActivo.Herramientas, 0.25m },
        { TipoActivo.AnimalesReproduccion, 0.25m }
    };

    [Theory]
    [MemberData(nameof(PorcentajesLey))]
    public void ObtenerPorcentajeLey_RetornaPorcentajeCorrecto(TipoActivo tipo, decimal porcentajeEsperado)
    {
        var porcentajeActual = _service.ObtenerPorcentajeLey(tipo);
        Assert.Equal(porcentajeEsperado, porcentajeActual);
    }

    [Fact]
    public void CalcularLineaRecta_Vehiculo_CalculaTablaCorrectamente()
    {
        // Arrange: Vehículo de Q50,000 con desecho Q5,000 (20% anual = Q10,000 cuota teórica)
        decimal costo = 50000m;
        decimal salvamento = 5000m;
        var tipo = TipoActivo.InstalacionesMaquinariaVehiculosMobiliario;

        // Act
        var resultado = _service.CalcularLineaRecta(costo, salvamento, tipo).ToList();

        // Assert
        Assert.NotEmpty(resultado);
        // Debe ser 5 años depreciando Q10,000 y el último ajustando para llegar exactamente a Q5,000
        var ultimoAnio = resultado.Last();
        Assert.Equal(salvamento, ultimoAnio.ValorEnLibros);
        Assert.Equal(costo - salvamento, ultimoAnio.DepreciacionAcumulada);
    }

    [Fact]
    public void CalcularLineaRecta_CostoInvalido_LanzaExcepcion()
    {
        Assert.Throws<ArgumentException>(() =>
            _service.CalcularLineaRecta(0m, 1000m, TipoActivo.Edificios).ToList()
        );
    }

    [Fact]
    public void CalcularLineaRecta_SalvamentoMayorQueCosto_LanzaExcepcion()
    {
        Assert.Throws<ArgumentException>(() =>
            _service.CalcularLineaRecta(5000m, 6000m, TipoActivo.Edificios).ToList()
        );
    }

    [Fact]
    public void CalcularLineaRecta_EquipoComputacion_33porciento_DepreciaEn3Anios()
    {
        decimal costo = 10000m;
        decimal salvamento = 1000m;
        var tipo = TipoActivo.EquipoComputacion;

        var resultado = _service.CalcularLineaRecta(costo, salvamento, tipo).ToList();

        Assert.Equal(3, resultado.Count);
        Assert.Equal(salvamento, resultado.Last().ValorEnLibros);
    }
}
