using System.Collections.Generic;

namespace DepreciacionApp.Services;

/// <summary>
/// Interfaz para la gestión contable y fiscal según las leyes de Guatemala:
/// - Ley del IVA (Decreto 27-92)
/// - Ley de Actualización Tributaria - LAT (Decreto 10-2012)
/// - Código de Comercio (Decreto 2-70, Art. 368)
/// </summary>
public interface IContabilidadGuatemalaService
{
    /// <summary>
    /// Retorna el porcentaje máximo legal de depreciación anual según el Art. 28 del Decreto 10-2012.
    /// </summary>
    decimal ObtenerPorcentajeMaximoLegal(TipoActivoGuatemala tipo);

    /// <summary>
    /// Desglosa el IVA según el régimen fiscal (General 12% vs Pequeño Contribuyente 5%) y aplica la regla 70/30 para inmuebles.
    /// </summary>
    DesgloseIvaDto CalcularDesgloseIva(RegistroCompraActivoDto compra);

    /// <summary>
    /// Realiza la conciliación de ISR comparando la depreciación contable vs fiscal y calculando el Gasto No Deducible.
    /// </summary>
    ConciliacionIsrDto ConciliarImportes(decimal cuotaContable, decimal cuotaFiscal);

    ConciliacionIsrDto CalcularConciliacionIsr(decimal baseDepreciable, TipoActivoGuatemala tipo, decimal? tasaContablePropuesta = null);

    /// <summary>
    /// Genera la partida contable de compra del activo fijo con partida doble cuadrada.
    /// </summary>
    PartidaContable GenerarPartidaCompra(RegistroCompraActivoDto compra, DesgloseIvaDto desglose, int numeroPartida = 1, string cuentaPago = "Bancos");

    /// <summary>
    /// Genera la partida de diario de ajuste anual/periódico por depreciación.
    /// </summary>
    PartidaContable GenerarPartidaDepreciacion(string nombreActivo, decimal cuotaDepreciacionAnual, int numeroPartida = 2, System.DateTime? fecha = null);
}
