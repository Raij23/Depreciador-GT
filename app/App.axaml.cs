using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using DepreciacionApp.ViewModels;
using DepreciacionApp.Views;
using DepreciacionApp.Services;

namespace DepreciacionApp;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            var vm = new MainWindowViewModel(
                new CalculoActivoService(new DepreciacionService(), new ContabilidadGuatemalaService()),
                new HistorialRepository(), new CsvExporter(), new ArchivoDialogs(() => window.StorageProvider));
            window.DataContext = vm;
            window.Opened += async (_, _) => await vm.CargarHistorialCommand.ExecuteAsync(null);
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
