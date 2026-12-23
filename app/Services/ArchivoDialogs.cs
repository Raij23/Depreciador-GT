using Avalonia.Platform.Storage;

namespace DepreciacionApp.Services;

public interface IArchivoDialogs
{
    Task<Stream?> ElegirExportacionAsync(string nombreSugerido);
    Task<string?> ElegirImportacionAsync();
}

public sealed class ArchivoDialogs(Func<IStorageProvider> proveedor) : IArchivoDialogs
{
    public async Task<Stream?> ElegirExportacionAsync(string nombreSugerido)
    {
        var archivo = await proveedor().SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Exportar depreciación", SuggestedFileName = nombreSugerido,
            DefaultExtension = "csv", ShowOverwritePrompt = true,
            FileTypeChoices = new[] { new FilePickerFileType("CSV") { Patterns = new[] { "*.csv" } } }
        });
        if (archivo is null) return null;
        var stream = await archivo.OpenWriteAsync();
        if (stream.CanSeek) stream.SetLength(0);
        return stream;
    }

    public async Task<string?> ElegirImportacionAsync()
    {
        var archivos = await proveedor().OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Importar historial JSON (se conserva el original)", AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("JSON") { Patterns = new[] { "*.json" } } }
        });
        if (archivos.Count == 0) return null;
        return archivos[0].TryGetLocalPath() ?? throw new IOException("Seleccione un archivo JSON local.");
    }
}
