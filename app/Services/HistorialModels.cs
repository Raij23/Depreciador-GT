using System.Text.Json.Serialization;

namespace DepreciacionApp.Services;

public class DepreciacionRegistro
{
    public required int Anio { get; set; }
    public required decimal CuotaAnual { get; set; }
    public required decimal DepreciacionAcumulada { get; set; }
    public required decimal ValorEnLibros { get; set; }
}

public class ActivoDepreciable
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Nombre { get; set; }
    public DateTime FechaCalculo { get; set; } = DateTime.Now;
    public required decimal CostoInicial { get; set; }
    public required decimal ValorSalvamento { get; set; }
    public TipoActivo? Tipo { get; set; }
    public string TipoNombre { get; set; } = string.Empty;
    public required List<DepreciacionRegistro> TablaDepreciacion { get; set; }
    public decimal BaseEfectiva { get; set; }
    public decimal TasaFiscal { get; set; }
    public decimal TasaContable { get; set; }
    public RegistroCompraActivoDto? Compra { get; set; }
    public DesgloseIvaDto? Desglose { get; set; }
    public PartidaContable? PartidaCompra { get; set; }
    public List<PeriodoContable> Periodos { get; set; } = new();
    public bool DatosIncompletos { get; set; }
    public string VersionCalculo { get; set; } = "2";
    public override string ToString() => $"{FechaCalculo:yyyy-MM-dd HH:mm} · {Nombre}{(DatosIncompletos ? " (importado: datos incompletos)" : "")}";
}

public record PeriodoContable(int Anio, DateTime FechaCierre, decimal CuotaFiscal, decimal CuotaContable,
    ConciliacionIsrDto Conciliacion, PartidaContable PartidaDepreciacion)
{
    public override string ToString() => $"Período {Anio} · {FechaCierre:yyyy-MM-dd}";
}

public class HistorialDocumento
{
    public required int Version { get; set; }
    public required List<ActivoDepreciable> Activos { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(HistorialDocumento))]
[JsonSerializable(typeof(List<ActivoDepreciable>))]
[JsonSerializable(typeof(List<DepreciacionRegistro>))]
public partial class AppJsonSerializerContext : JsonSerializerContext { }
