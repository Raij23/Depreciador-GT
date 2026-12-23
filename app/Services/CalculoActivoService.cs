namespace DepreciacionApp.Services;

public interface ICalculoActivoService
{
    ActivoDepreciable Calcular(RegistroCompraActivoDto compra, TipoActivo tipo, decimal salvamento);
}

public sealed class CalculoActivoService : ICalculoActivoService
{
    private readonly IDepreciacionService _depreciacion;
    private readonly IContabilidadGuatemalaService _contabilidad;
    private readonly TimeProvider _reloj;
    public CalculoActivoService(IDepreciacionService depreciacion, IContabilidadGuatemalaService contabilidad, TimeProvider? reloj = null)
    {
        _depreciacion = depreciacion;
        _contabilidad = contabilidad;
        _reloj = reloj ?? TimeProvider.System;
    }

    public ActivoDepreciable Calcular(RegistroCompraActivoDto compra, TipoActivo tipo, decimal salvamento)
    {
        if (string.IsNullOrWhiteSpace(compra.NombreActivo) || string.IsNullOrWhiteSpace(compra.NumeroFactura) || string.IsNullOrWhiteSpace(compra.Proveedor))
            throw new ArgumentException("Complete nombre del activo, número de factura y proveedor.");
        if (compra.FechaAdquisicion is null) throw new ArgumentException("Seleccione la fecha de adquisición.");
        var categoria = CatalogoActivos.Obtener(tipo);
        if (compra.TipoActivo != categoria.TipoContable) throw new ArgumentException("La clasificación de la compra no coincide con el activo.");
        var desglose = _contabilidad.CalcularDesgloseIva(compra);
        var tasaContable = compra.TasaDepreciacionContablePersonalizada ?? categoria.Tasa;
        if (tasaContable < 0 || tasaContable > 1 || (tasaContable > 0 && tasaContable < .0001m))
            throw new ArgumentException("La tasa contable debe ser cero o estar entre 0.01% y 100%.");
        decimal baseEfectiva = desglose.ValorEdificioDepreciable;
        List<DepreciacionRegistro> fiscal;
        List<DepreciacionRegistro> contable;
        if (tipo == TipoActivo.Terrenos)
        {
            if (salvamento != 0 || tasaContable != 0) throw new ArgumentException("Los terrenos no admiten depreciación ni salvamento en este modelo; use cero.");
            fiscal = new(); contable = new();
        }
        else
        {
            fiscal = _depreciacion.CalcularConTasa(baseEfectiva, salvamento, categoria.Tasa);
            contable = _depreciacion.CalcularConTasa(baseEfectiva, salvamento, tasaContable);
        }
        var periodos = new List<PeriodoContable>();
        int cantidad = Math.Max(fiscal.Count, contable.Count);
        if (compra.FechaAdquisicion.Value.Year + cantidad > 9999)
            throw new ArgumentException("La tasa genera períodos fuera del rango de fechas admitido.");
        for (int i = 0; i < cantidad; i++)
        {
            decimal cuotaFiscal = fiscal.ElementAtOrDefault(i)?.CuotaAnual ?? 0;
            decimal cuotaContable = contable.ElementAtOrDefault(i)?.CuotaAnual ?? 0;
            // Períodos completos de doce meses; no se calcula prorrateo por ejercicio fiscal.
            var cierre = compra.FechaAdquisicion.Value.Date.AddYears(i + 1).AddDays(-1);
            periodos.Add(new PeriodoContable(i + 1, cierre, cuotaFiscal, cuotaContable,
                _contabilidad.ConciliarImportes(cuotaContable, cuotaFiscal),
                _contabilidad.GenerarPartidaDepreciacion(compra.NombreActivo, cuotaContable, i + 2, cierre)));
        }
        return new ActivoDepreciable
        {
            Nombre = compra.NombreActivo.Trim(), FechaCalculo = _reloj.GetLocalNow().DateTime,
            CostoInicial = desglose.BaseCostoDepreciableTotal, BaseEfectiva = baseEfectiva,
            ValorSalvamento = salvamento, Tipo = tipo, TipoNombre = categoria.Nombre,
            TasaFiscal = categoria.Tasa, TasaContable = tasaContable, Compra = compra, Desglose = desglose,
            TablaDepreciacion = fiscal, Periodos = periodos,
            PartidaCompra = _contabilidad.GenerarPartidaCompra(compra, desglose)
        };
    }
}
