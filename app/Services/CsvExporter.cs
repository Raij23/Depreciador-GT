using System.Globalization;
using System.Text;

namespace DepreciacionApp.Services;

public interface ICsvExporter
{
    Task ExportarAsync(ActivoDepreciable activo, Stream destino);
}

public sealed class CsvExporter : ICsvExporter
{
    public static string NombreSugerido(string nombre)
    {
        var limpio = new string(nombre.Take(80).Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_').ToArray());
        if (string.IsNullOrWhiteSpace(limpio)) limpio = "activo";
        return $"depreciacion_{limpio}_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
    }

    private static string Texto(string valor)
    {
        // Evita interpretar etiquetas suministradas por el usuario como fórmulas en hojas de cálculo.
        if (valor.TrimStart().StartsWith('=') || valor.TrimStart().StartsWith('+') ||
            valor.TrimStart().StartsWith('-') || valor.TrimStart().StartsWith('@')) valor = "'" + valor;
        return "\"" + valor.Replace("\"", "\"\"") + "\"";
    }
    private static string Numero(decimal valor) => valor.ToString("F2", CultureInfo.InvariantCulture);

    public async Task ExportarAsync(ActivoDepreciable activo, Stream destino)
    {
        using var writer = new StreamWriter(destino, new UTF8Encoding(true), leaveOpen: true);
        await writer.WriteLineAsync("Activo,Tipo,Año,Cuota fiscal (Q),Depreciación acumulada fiscal (Q),Valor en libros fiscal (Q),Cuota contable (Q),Gasto no deducible (Q),ISR adicional estimado (Q)");
        int cantidad = Math.Max(activo.TablaDepreciacion.Count, activo.Periodos.Count);
        for (int i = 0; i < cantidad; i++)
        {
            var fiscal = activo.TablaDepreciacion.ElementAtOrDefault(i);
            var periodo = activo.Periodos.ElementAtOrDefault(i);
            var ultima = activo.TablaDepreciacion.LastOrDefault();
            string[] campos = { Texto(activo.Nombre), Texto(activo.TipoNombre), (i + 1).ToString(CultureInfo.InvariantCulture),
                Numero(fiscal?.CuotaAnual ?? 0), Numero(fiscal?.DepreciacionAcumulada ?? ultima?.DepreciacionAcumulada ?? 0),
                Numero(fiscal?.ValorEnLibros ?? ultima?.ValorEnLibros ?? activo.CostoInicial),
                periodo is null ? "" : Numero(periodo.CuotaContable),
                periodo is null ? "" : Numero(periodo.Conciliacion.GastoNoDeducibleAnual),
                periodo is null ? "" : Numero(periodo.Conciliacion.ImpuestoIsrAdicionalGastoNoDeducible) };
            await writer.WriteLineAsync(string.Join(",", campos));
        }
    }
}
