using System.Text.Json;

namespace DepreciacionApp.Services;

public interface IHistorialRepository
{
    string RutaArchivo { get; }
    Task<List<ActivoDepreciable>> CargarAsync();
    Task GuardarAsync(ActivoDepreciable activo);
    Task<int> ImportarAsync(string rutaOrigen);
    Task<int> MigrarAsync();
}

public sealed class HistorialRepository : IHistorialRepository
{
    private readonly TimeSpan _tiempoEsperaBloqueo;
    public string RutaArchivo { get; }
    public HistorialRepository(string? rutaArchivo = null, TimeSpan? tiempoEsperaBloqueo = null)
    {
        var directorio = Environment.GetEnvironmentVariable("DEPRECIACION_DATA_DIR");
        if (string.IsNullOrWhiteSpace(directorio))
            directorio = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DepreciadorGT");
        RutaArchivo = Path.GetFullPath(rutaArchivo ?? Path.Combine(directorio, "datos_depreciacion.json"));
        _tiempoEsperaBloqueo = tiempoEsperaBloqueo ?? TimeSpan.FromSeconds(5);
    }

    // El archivo de bloqueo permanece: borrarlo permitiría bloquear distintos inodos simultáneamente.
    private async Task<FileStream> BloquearAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(RutaArchivo)!);
        var limite = DateTime.UtcNow.Add(_tiempoEsperaBloqueo);
        while (true)
        {
            try { return new FileStream(RutaArchivo + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (DateTime.UtcNow < limite) { await Task.Delay(50); }
            catch (IOException ex)
            {
                throw new IOException("El historial está en uso por otra instancia. Intente de nuevo en unos segundos.", ex);
            }
        }
    }

    public async Task<List<ActivoDepreciable>> CargarAsync()
    {
        using var bloqueo = await BloquearAsync();
        return await LeerActualAsync();
    }

    private async Task<List<ActivoDepreciable>> LeerActualAsync()
    {
        try { return Leer(await File.ReadAllTextAsync(RutaArchivo), permitirAntiguo: false); }
        catch (FileNotFoundException) { return new(); }
        // Un archivo inaccesible o dañado nunca se interpreta como un historial vacío.
    }

    public async Task GuardarAsync(ActivoDepreciable activo)
    {
        Validar(new List<ActivoDepreciable> { activo });
        using var bloqueo = await BloquearAsync();
        var activos = await LeerActualAsync();
        if (activos.Any(a => a.Id == activo.Id)) throw new InvalidDataException("El cálculo ya existe en el historial.");
        activos.Add(activo);
        await EscribirAsync(activos);
    }

    public async Task<int> MigrarAsync()
    {
        using var bloqueo = await BloquearAsync();
        var texto = await File.ReadAllTextAsync(RutaArchivo);
        using var json = JsonDocument.Parse(texto);
        if (json.RootElement.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("La migración solo se aplica a archivos antiguos sin versión.");
        var activos = Leer(texto, permitirAntiguo: true);
        File.Copy(RutaArchivo, RutaArchivo + $".migracion-{Guid.NewGuid():N}.bak", overwrite: false);
        await EscribirAsync(activos);
        return activos.Count;
    }

    public async Task<int> ImportarAsync(string rutaOrigen)
    {
        if (Path.GetFullPath(rutaOrigen) == RutaArchivo)
            throw new InvalidDataException("Para convertir el archivo activo use Migrar historial antiguo.");
        var importados = Leer(await File.ReadAllTextAsync(rutaOrigen), permitirAntiguo: true);
        using var bloqueo = await BloquearAsync();
        var activos = await LeerActualAsync();
        var ids = activos.Select(a => a.Id).ToHashSet();
        var nuevos = importados.Where(a => ids.Add(a.Id)).ToList();
        if (nuevos.Count == 0) return 0;
        // Se conserva una copia exacta del origen, además de dejarlo intacto.
        File.Copy(rutaOrigen, RutaArchivo + $".importacion-{Guid.NewGuid():N}.bak", overwrite: false);
        activos.AddRange(nuevos);
        await EscribirAsync(activos);
        return nuevos.Count;
    }

    private async Task EscribirAsync(List<ActivoDepreciable> activos)
    {
        var temporal = RutaArchivo + $".{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var stream = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, new HistorialDocumento { Version = 2, Activos = activos },
                    AppJsonSerializerContext.Default.HistorialDocumento);
                await stream.FlushAsync();
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(RutaArchivo)) File.Replace(temporal, RutaArchivo, RutaArchivo + ".bak");
            else File.Move(temporal, RutaArchivo);
        }
        finally { if (File.Exists(temporal)) File.Delete(temporal); }
    }

    private static List<ActivoDepreciable> Leer(string texto, bool permitirAntiguo)
    {
        try
        {
            using var json = JsonDocument.Parse(texto);
            var root = json.RootElement;
            List<ActivoDepreciable> activos;
            if (root.ValueKind == JsonValueKind.Object)
            {
                var doc = JsonSerializer.Deserialize(texto, AppJsonSerializerContext.Default.HistorialDocumento)
                    ?? throw new InvalidDataException("Historial vacío o inválido.");
                if (doc.Version != 2) throw new InvalidDataException($"Versión de historial no compatible: {doc.Version}.");
                activos = doc.Activos;
            }
            else if (root.ValueKind == JsonValueKind.Array)
            {
                if (!permitirAntiguo) throw new InvalidDataException("Formato antiguo: use Migrar historial antiguo. El archivo permanece intacto.");
                if (root.GetArrayLength() == 0) return new();
                if (root[0].ValueKind != JsonValueKind.Object) throw new InvalidDataException("Formato antiguo no reconocido.");
                if (root[0].TryGetProperty("Anio", out _))
                {
                    var tabla = JsonSerializer.Deserialize(texto, AppJsonSerializerContext.Default.ListDepreciacionRegistro)!;
                    if (tabla.Count == 0 || tabla.Any(r => r is null)) throw new InvalidDataException("Tabla antigua inválida.");
                    activos = new()
                    {
                        new ActivoDepreciable
                        {
                            Nombre = "Tabla importada (clasificación y fecha originales desconocidas)",
                            CostoInicial = tabla[0].ValorEnLibros + tabla[0].CuotaAnual,
                            ValorSalvamento = tabla[^1].ValorEnLibros,
                            TablaDepreciacion = tabla, DatosIncompletos = true, VersionCalculo = "legado",
                            TipoNombre = "Clasificación desconocida"
                        }
                    };
                }
                else
                {
                    activos = JsonSerializer.Deserialize(texto, AppJsonSerializerContext.Default.ListActivoDepreciable)!;
                    foreach (var activo in activos)
                    {
                        if (activo is null) throw new InvalidDataException("Activo nulo en el historial.");
                        activo.DatosIncompletos = true;
                        activo.VersionCalculo = "legado";
                    }
                }
            }
            else throw new InvalidDataException("Formato de historial no reconocido.");
            Validar(activos);
            return activos;
        }
        catch (JsonException ex) { throw new InvalidDataException("No se puede leer el historial: JSON dañado o incompleto. No se ha sobrescrito.", ex); }
    }

    private static void Validar(List<ActivoDepreciable>? activos)
    {
        if (activos is null) throw new InvalidDataException("Falta la lista de activos.");
        var ids = new HashSet<Guid>();
        foreach (var a in activos)
        {
            if (a is null || a.Id == Guid.Empty || !ids.Add(a.Id) || string.IsNullOrWhiteSpace(a.Nombre) ||
                a.CostoInicial <= 0 || a.ValorSalvamento < 0 || a.ValorSalvamento > a.CostoInicial ||
                (a.Tipo.HasValue && !Enum.IsDefined(a.Tipo.Value)) || a.TablaDepreciacion is null || a.Periodos is null)
                throw new InvalidDataException("El historial contiene un activo inválido o duplicado.");
            int anio = 0;
            foreach (var r in a.TablaDepreciacion)
            {
                if (r is null || r.Anio != ++anio || r.CuotaAnual < 0 || r.DepreciacionAcumulada < 0 || r.ValorEnLibros < 0)
                    throw new InvalidDataException("El historial contiene una tabla inválida.");
            }
            if (!a.DatosIncompletos && (a.Compra is null || a.Desglose is null || a.PartidaCompra is null || !a.PartidaCompra.EsCuadrada))
                throw new InvalidDataException("Faltan los datos contables del cálculo.");
            if (a.Periodos.Any(p => p is null || p.Conciliacion is null || p.PartidaDepreciacion is null || !p.PartidaDepreciacion.EsCuadrada))
                throw new InvalidDataException("El historial contiene períodos contables inválidos.");
        }
    }
}
