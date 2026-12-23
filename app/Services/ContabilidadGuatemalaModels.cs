using System;
using System.Collections.Generic;
using System.Linq;

namespace DepreciacionApp.Services;

/// <summary>
/// Régimen tributario de la factura de adquisición de activos según la Ley del IVA (Decreto 27-92 y reformas).
/// </summary>
public enum TipoFacturaOrigen
{
    /// <summary>
    /// Régimen General del IVA (12% incluido). Genera derecho a Crédito Fiscal (Art. 16 Decreto 27-92).
    /// </summary>
    GeneralIVA,

    /// <summary>
    /// Régimen de Pequeño Contribuyente (5% pago directo). No genera Crédito Fiscal para el comprador;
    /// el impuesto forma parte del costo del activo (Art. 47 y 48 Decreto 27-92).
    /// </summary>
    PequenoContribuyente,

    /// <summary>
    /// Operación exenta de IVA o no sujeta a tributación.
    /// </summary>
    Exento
}

/// <summary>
/// Clasificación de activos fijos según los porcentajes máximos de depreciación anual
/// estipulados en el Artículo 28 del Decreto 10-2012 (Ley de Actualización Tributaria de Guatemala).
/// </summary>
public enum TipoActivoGuatemala
{
    /// <summary>
    /// Edificios, construcciones e instalaciones adheridas a inmuebles (5% anual).
    /// Si no se desglosa el terreno, el Art. 26 asigna 70% a construcción y 30% a terreno.
    /// </summary>
    Edificios,

    /// <summary>
    /// Mobiliario y equipo de oficina (20% anual).
    /// </summary>
    MobiliarioEquipoOficina,

    /// <summary>
    /// Maquinaria, vehículos en general, instalaciones no adheridas y herramientas pesadas (20% anual).
    /// </summary>
    MaquinariaVehiculosHerramientas,

    /// <summary>
    /// Equipo de computación y programas informáticos (33.33% anual).
    /// </summary>
    EquipoComputacion,

    /// <summary>
    /// Herramientas, mantelería, cristalería (25% anual).
    /// </summary>
    HerramientasManteleriaCristaleria,

    /// <summary>
    /// Otros bienes muebles depreciables (10% anual).
    /// </summary>
    OtrosBienesMuebles,

    /// <summary>
    /// Terrenos e inmuebles no sujetos a depreciación (0%).
    /// </summary>
    Terrenos,
    ArbolesArbustivos,
    AnimalesReproduccion
}

/// <summary>
/// DTO con la información completa de adquisición de un activo fijo para efectos fiscales y contables en Guatemala.
/// </summary>
public record RegistroCompraActivoDto(
    string NombreActivo,
    decimal MontoFacturaTotal,
    TipoFacturaOrigen TipoFactura,
    TipoActivoGuatemala TipoActivo,
    bool IncluyeTerrenoSinDesglosar = false,
    bool IvaNoAcreditableCapitalizable = false,
    decimal? TasaDepreciacionContablePersonalizada = null,
    DateTime? FechaAdquisicion = null,
    string Proveedor = "",
    string NumeroFactura = ""
);

/// <summary>
/// Resultado del desglose fiscal de IVA y asignación de valor depreciable.
/// </summary>
public record DesgloseIvaDto(
    decimal MontoFacturaTotal,
    decimal BaseCostoDepreciableTotal,
    decimal ValorEdificioDepreciable,
    decimal ValorTerrenoNoDepreciable,
    decimal IvaCreditoFiscal,
    decimal IvaCapitalizadoAlCosto
);

/// <summary>
/// Resultado de la conciliación fiscal de ISR determinando gastos deducibles y no deducibles (Decreto 10-2012).
/// </summary>
public record ConciliacionIsrDto(
    decimal DepreciacionContableAnual,
    decimal DepreciacionFiscalDeducibleAnual,
    decimal GastoNoDeducibleAnual,
    decimal ImpuestoIsrAdicionalGastoNoDeducible,
    decimal EscudoFiscalIsrAnual
);

/// <summary>
/// Apunte o renglón contable individual dentro de una partida de diario (Código de Comercio Art. 368).
/// </summary>
public record AsientoLinea(
    int NumeroLinea,
    string CodigoCuenta,
    string NombreCuenta,
    decimal Debe,
    decimal Haber
);

/// <summary>
/// Partida contable de diario estructurada con validación de partida doble.
/// </summary>
public record PartidaContable(
    int NumeroPartida,
    DateTime Fecha,
    string Concepto,
    List<AsientoLinea> Lineas
)
{
    public decimal TotalDebe => Math.Round(Lineas.Sum(l => l.Debe), 2, MidpointRounding.AwayFromZero);
    public decimal TotalHaber => Math.Round(Lineas.Sum(l => l.Haber), 2, MidpointRounding.AwayFromZero);
    public bool EsCuadrada => Math.Abs(TotalDebe - TotalHaber) < 0.01m;
}
