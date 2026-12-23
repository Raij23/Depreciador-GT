using System;
using System.Collections.Generic;
using System.Linq;

namespace DepreciacionApp.Services;

/// <summary>
/// Servicio de dominio contable y tributario para Guatemala.
/// Referencias utilizadas por el modelo (no sustituye una revisión tributaria):
/// - Ley del IVA (Decreto 27-92 y reformas)
/// - Ley de Actualización Tributaria (Decreto 10-2012, Arts. 21, 22, 26, 28, 36)
/// - Código de Comercio de Guatemala (Decreto 2-70, Art. 368)
/// </summary>
public class ContabilidadGuatemalaService : IContabilidadGuatemalaService
{
    public const decimal TASA_IVA_GENERAL = 0.12m;
    public const decimal TASA_ISR_SOBRE_UTILIDADES = 0.25m;

    /// <summary>
    /// Devuelve el porcentaje máximo legal de depreciación anual (Decreto 10-2012, Art. 28).
    /// </summary>
    public decimal ObtenerPorcentajeMaximoLegal(TipoActivoGuatemala tipo) => CatalogoActivos.ObtenerTasa(tipo);

    /// <summary>
    /// Calcula la separación de la Base Imponible y el Crédito Fiscal (IVA 12%) o costo capitalizado
    /// y la asignación del 70% edificio / 30% terreno si aplica (Art. 26 Decreto 10-2012).
    /// </summary>
    public DesgloseIvaDto CalcularDesgloseIva(RegistroCompraActivoDto compra)
    {
        ArgumentNullException.ThrowIfNull(compra);
        Moneda.Validar(compra.MontoFacturaTotal, "Monto de factura", false);
        _ = ObtenerPorcentajeMaximoLegal(compra.TipoActivo);
        if (!Enum.IsDefined(compra.TipoFactura)) throw new ArgumentException("Tipo de factura no reconocido.");
        if (compra.IncluyeTerrenoSinDesglosar && compra.TipoActivo != TipoActivoGuatemala.Edificios)
            throw new ArgumentException("El desglose de terreno solo corresponde a edificios.");

        decimal baseDepreciable;
        decimal ivaCreditoFiscal = 0m;
        decimal ivaCapitalizado = 0m;

        switch (compra.TipoFactura)
        {
            case TipoFacturaOrigen.GeneralIVA:
                if (compra.IvaNoAcreditableCapitalizable)
                {
                    // Si el IVA no es acreditable por política o ley, se capitaliza al valor de adquisición
                    decimal baseNeta = Math.Round(compra.MontoFacturaTotal / (1m + TASA_IVA_GENERAL), 2, MidpointRounding.AwayFromZero);
                    ivaCapitalizado = Math.Round(compra.MontoFacturaTotal - baseNeta, 2, MidpointRounding.AwayFromZero);
                    baseDepreciable = compra.MontoFacturaTotal;
                }
                else
                {
                    // Art. 16 Decreto 27-92: Desglose estándar de IVA Crédito Fiscal por Cobrar
                    baseDepreciable = Math.Round(compra.MontoFacturaTotal / (1m + TASA_IVA_GENERAL), 2, MidpointRounding.AwayFromZero);
                    ivaCreditoFiscal = Math.Round(compra.MontoFacturaTotal - baseDepreciable, 2, MidpointRounding.AwayFromZero);
                }
                break;

            case TipoFacturaOrigen.PequenoContribuyente:
                // Arts. 47 y 48 Decreto 27-92: Facturas de Pequeño Contribuyente (5%) no generan Crédito Fiscal para el comprador.
                // El impuesto constituye costo del activo fijo.
                baseDepreciable = compra.MontoFacturaTotal;
                break;

            case TipoFacturaOrigen.Exento:
                baseDepreciable = compra.MontoFacturaTotal;
                break;

            default:
                baseDepreciable = compra.MontoFacturaTotal;
                break;
        }

        decimal valorEdificio = baseDepreciable;
        decimal valorTerreno = 0m;

        // Art. 26 Decreto 10-2012: Inmuebles sin desglose específico del terreno presumen 70% edificio y 30% terreno.
        if (compra.TipoActivo == TipoActivoGuatemala.Edificios && compra.IncluyeTerrenoSinDesglosar)
        {
            valorEdificio = Math.Round(baseDepreciable * 0.70m, 2, MidpointRounding.AwayFromZero);
            valorTerreno = baseDepreciable - valorEdificio;
        }
        else if (compra.TipoActivo == TipoActivoGuatemala.Terrenos)
        {
            valorEdificio = 0m;
            valorTerreno = baseDepreciable;
        }

        return new DesgloseIvaDto(
            MontoFacturaTotal: compra.MontoFacturaTotal,
            BaseCostoDepreciableTotal: baseDepreciable,
            ValorEdificioDepreciable: valorEdificio,
            ValorTerrenoNoDepreciable: valorTerreno,
            IvaCreditoFiscal: ivaCreditoFiscal,
            IvaCapitalizadoAlCosto: ivaCapitalizado
        );
    }

    /// <summary>
    /// Conciliación fiscal entre la depreciación contable solicitada y la máxima legal permitida.
    /// Determina excesos como Gastos No Deducibles para la Declaración Jurada Anual del ISR.
    /// </summary>
    public ConciliacionIsrDto CalcularConciliacionIsr(decimal baseDepreciable, TipoActivoGuatemala tipo, decimal? tasaContablePropuesta = null)
    {
        Moneda.Validar(baseDepreciable, "Base depreciable");
        decimal porcentajeFiscal = ObtenerPorcentajeMaximoLegal(tipo);
        decimal porcentajeContable = tasaContablePropuesta ?? porcentajeFiscal;
        if (porcentajeContable < 0 || porcentajeContable > 1 || (porcentajeContable > 0 && porcentajeContable < .0001m))
            throw new ArgumentException("La tasa contable debe ser cero o estar entre 0.01% y 100%.");
        return ConciliarImportes(Moneda.Redondear(baseDepreciable * porcentajeContable),
            Moneda.Redondear(baseDepreciable * porcentajeFiscal));
    }

    public ConciliacionIsrDto ConciliarImportes(decimal cuotaContable, decimal cuotaFiscal)
    {
        Moneda.Validar(cuotaContable, "Cuota contable");
        Moneda.Validar(cuotaFiscal, "Cuota fiscal");
        decimal exceso = Math.Max(0, cuotaContable - cuotaFiscal);
        decimal deducible = Math.Min(cuotaContable, cuotaFiscal);
        return new ConciliacionIsrDto(cuotaContable, deducible, exceso,
            Moneda.Redondear(exceso * TASA_ISR_SOBRE_UTILIDADES),
            Moneda.Redondear(deducible * TASA_ISR_SOBRE_UTILIDADES));
    }

    /// <summary>
    /// Genera la partida contable de diario para el registro de compra del activo (Código de Comercio Art. 368).
    /// </summary>
    public PartidaContable GenerarPartidaCompra(RegistroCompraActivoDto compra, DesgloseIvaDto desglose, int numeroPartida = 1, string cuentaPago = "Bancos")
    {
        if (desglose != CalcularDesgloseIva(compra))
            throw new ArgumentException("El desglose no corresponde a la compra.");
        var lineas = new List<AsientoLinea>();
        int numLinea = 1;

        if (compra.TipoActivo == TipoActivoGuatemala.Edificios && compra.IncluyeTerrenoSinDesglosar)
        {
            lineas.Add(new AsientoLinea(numLinea++, "1.02.01", $"Edificios y Construcciones ({compra.NombreActivo})", desglose.ValorEdificioDepreciable, 0m));
            lineas.Add(new AsientoLinea(numLinea++, "1.02.02", $"Terrenos ({compra.NombreActivo})", desglose.ValorTerrenoNoDepreciable, 0m));
        }
        else if (compra.TipoActivo == TipoActivoGuatemala.Terrenos)
        {
            lineas.Add(new AsientoLinea(numLinea++, "1.02.02", $"Terrenos ({compra.NombreActivo})", desglose.ValorTerrenoNoDepreciable, 0m));
        }
        else
        {
            string codigoCuenta = ObtenerCodigoCuentaActivo(compra.TipoActivo);
            lineas.Add(new AsientoLinea(numLinea++, codigoCuenta, $"{compra.NombreActivo}", desglose.BaseCostoDepreciableTotal, 0m));
        }

        if (desglose.IvaCreditoFiscal > 0m)
        {
            lineas.Add(new AsientoLinea(numLinea++, "1.01.05", "IVA Crédito Fiscal por Cobrar", desglose.IvaCreditoFiscal, 0m));
        }

        lineas.Add(new AsientoLinea(numLinea++, "1.01.01", cuentaPago, 0m, desglose.MontoFacturaTotal));

        string concepto = $"Registro de adquisición de {compra.NombreActivo} según factura {compra.NumeroFactura} de {compra.Proveedor}. Régimen: {compra.TipoFactura}.";

        var partida = new PartidaContable(numeroPartida, compra.FechaAdquisicion ?? DateTime.Now, concepto, lineas);
        if (!partida.EsCuadrada) throw new InvalidOperationException("La partida de compra no cuadra.");
        return partida;
    }

    /// <summary>
    /// Genera la partida de diario de ajuste anual de depreciación.
    /// </summary>
    public PartidaContable GenerarPartidaDepreciacion(string nombreActivo, decimal cuotaDepreciacionAnual, int numeroPartida = 2, DateTime? fecha = null)
    {
        Moneda.Validar(cuotaDepreciacionAnual, "Cuota de depreciación");
        var lineas = new List<AsientoLinea>
        {
            new AsientoLinea(1, "5.01.10", $"Depreciación Gasto - {nombreActivo}", cuotaDepreciacionAnual, 0m),
            new AsientoLinea(2, "1.02.99", $"Depreciación Acumulada - {nombreActivo}", 0m, cuotaDepreciacionAnual)
        };

        string concepto = cuotaDepreciacionAnual == 0m
            ? $"Sin depreciación contable en este período para el activo {nombreActivo}."
            : $"Registro de depreciación contable del período correspondiente al activo {nombreActivo}.";

        return new PartidaContable(numeroPartida, fecha ?? DateTime.Now, concepto, lineas);
    }

    private string ObtenerCodigoCuentaActivo(TipoActivoGuatemala tipo) => tipo switch
    {
        TipoActivoGuatemala.Edificios => "1.02.01",
        TipoActivoGuatemala.MobiliarioEquipoOficina => "1.02.03",
        TipoActivoGuatemala.MaquinariaVehiculosHerramientas => "1.02.04",
        TipoActivoGuatemala.EquipoComputacion => "1.02.05",
        TipoActivoGuatemala.HerramientasManteleriaCristaleria => "1.02.06",
        TipoActivoGuatemala.OtrosBienesMuebles => "1.02.07",
        TipoActivoGuatemala.Terrenos => "1.02.02",
        _ => "1.02.90"
    };
}
